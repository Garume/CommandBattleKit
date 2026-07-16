using CommandBattle.Kernel;

namespace CommandBattle.Online;

public sealed class OnlineBattleApplication
{
    private static readonly IReadOnlyDictionary<TeamSide, int> EmptyTeamResources = default(TeamResourceSnapshot);

    private readonly IOnlineBattleRepository _repository;
    private readonly IIdempotencyStore _idempotencyStore;
    private readonly IViewerCommandTokenStore _tokenStore;
    private readonly object _createBattleSyncRoot = new();

    public OnlineBattleApplication(
        IOnlineBattleRepository? repository = null,
        IIdempotencyStore? idempotencyStore = null,
        IViewerCommandTokenStore? tokenStore = null)
    {
        _repository = repository ?? new InMemoryOnlineBattleRepository();
        _idempotencyStore = idempotencyStore ?? new InMemoryIdempotencyStore();
        _tokenStore = tokenStore ?? new InMemoryViewerCommandTokenStore();
    }

    public CreateOnlineBattleResult CreateBattle(OnlineBattleDefinition definition)
    {
        if (definition.PlayerSides.Count == 0)
        {
            throw new ArgumentException("Online battle must have at least one player.", nameof(definition));
        }

        lock (_createBattleSyncRoot)
        {
            if (_repository.TryGet(definition.BattleId, out var existing))
            {
                return new CreateOnlineBattleResult(existing.BattleId, existing.PlayerIds);
            }

            var engine = new BattleEngine(definition.Rules);
            var state = engine.Initialize(definition.Setup);
            var session = new OnlineBattleSession(
                definition.BattleId,
                definition.RulesetId,
                definition.RulesVersion,
                definition.Setup,
                definition.Rules,
                engine,
                state,
                definition.PlayerSides);

            _repository.Add(session);
            return new CreateOnlineBattleResult(definition.BattleId, session.PlayerIds);
        }
    }

    public OnlinePlayerView GetPlayerView(GetPlayerViewRequest request, AuthenticatedPlayer viewer)
    {
        var session = GetSession(request.BattleId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, viewer.PlayerId);
            return ProjectPlayerView(session, viewer.PlayerId);
        }
    }

    public OnlineBattleUpdate GetBattleUpdates(GetBattleUpdatesRequest request, AuthenticatedPlayer viewer)
    {
        var session = GetSession(request.BattleId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, viewer.PlayerId);
            var events = CreateVisibleEventsAfter(session, viewer.PlayerId, request.AfterViewerSequence);

            return new OnlineBattleUpdate(
                session.BattleId,
                events,
                ProjectPlayerView(session, viewer.PlayerId));
        }
    }

    public OnlineReconnectSnapshot GetReconnectSnapshot(GetReconnectSnapshotRequest request, AuthenticatedPlayer viewer)
    {
        var session = GetSession(request.BattleId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, viewer.PlayerId);
            var events = CreateVisibleEventsAfter(session, viewer.PlayerId, request.AfterViewerSequence);
            var view = ProjectPlayerView(session, viewer.PlayerId);

            return new OnlineReconnectSnapshot(
                session.BattleId,
                "Player",
                view.Cursor,
                events,
                view);
        }
    }

    public SubmitCommandResponse SubmitCommand(CommandSubmitDto command, AuthenticatedPlayer viewer)
    {
        var key = new IdempotencyKey(command.BattleId, viewer.PlayerId, command.RequestId);
        var payloadFingerprint = CreateSubmitFingerprint(command);
        if (_idempotencyStore.TryGet(key, payloadFingerprint, out var cached, out var proposalMismatch))
        {
            return cached with
            {
                FromIdempotencyCache = true,
                ProposalMismatch = proposalMismatch
            };
        }

        var session = GetSession(command.BattleId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, viewer.PlayerId);

            if (IsOutOfOrder(session, viewer.PlayerId, command.ClientSequence))
            {
                var rejectedResponse = CreateRejectedResponse(session, viewer.PlayerId, command.RequestId, "Client sequence is duplicate or out of order.");
                _idempotencyStore.Save(key, payloadFingerprint, rejectedResponse);
                return rejectedResponse;
            }

            SubmitCommandResponse response;
            if (session.State.Phase == BattlePhase.Completed)
            {
                response = new SubmitCommandResponse(
                    command.BattleId,
                    command.RequestId,
                    SubmitCommandStatus.BattleCompleted,
                    null,
                    VisibleEventLogBatch.Empty,
                    ProjectPlayerView(session, viewer.PlayerId),
                    "Battle has already completed.");
            }
            else
            {
                response = ResolveAndApplyCommand(session, command, viewer.PlayerId);
            }

            UpdateClientSequence(session, viewer.PlayerId, command.ClientSequence);
            _idempotencyStore.Save(key, payloadFingerprint, response);
            _repository.Save(session);
            return response;
        }
    }

    public BattleState GetAuthoritativeStateForDebug(string battleId)
    {
        return GetSession(battleId).State;
    }

    private SubmitCommandResponse ResolveAndApplyCommand(
        OnlineBattleSession session,
        CommandSubmitDto command,
        PlayerId playerId)
    {
        var tokenResolution = _tokenStore.Resolve(
            session.BattleId,
            playerId,
            command.InputToken,
            command.LegalCommandToken,
            session.State.StateVersion);

        if (!tokenResolution.IsResolved || tokenResolution.Binding is null)
        {
            return CreateResyncResponse(session, playerId, command.RequestId, tokenResolution.Reason ?? "Command token could not be resolved.");
        }

        var binding = tokenResolution.Binding.Value;
        if (command.Intent is not null && command.Intent != binding.Intent)
        {
            return CreateRejectedResponse(session, playerId, command.RequestId, "Submitted intent does not match the legal command token.");
        }

        if (!PlayerControlsActor(session, playerId, binding.ActorId))
        {
            return CreateRejectedResponse(session, playerId, command.RequestId, "Player cannot command this actor.");
        }

        var currentLegal = session.Engine.GetLegalCommands(session.State);
        var hasMatchingLegal = false;
        for (var i = 0; i < currentLegal.Count; i++)
        {
            if (LegalCommandMatches(currentLegal[i], binding.ActorId, binding.Intent))
            {
                hasMatchingLegal = true;
                break;
            }
        }

        if (!hasMatchingLegal || CreateLegalCommandFingerprint(binding.ActorId, binding.Intent) != binding.Fingerprint)
        {
            return CreateResyncResponse(session, playerId, command.RequestId, "Legal command token no longer matches the current state.");
        }

        var serverCommandId = new CommandId(session.NextCommandSequence);
        session.NextCommandSequence++;
        var envelope = new CommandEnvelope(serverCommandId, binding.ActorId, binding.Intent);
        var result = session.Engine.ApplyCommand(session.State, envelope);

        if (!result.Accepted)
        {
            return new SubmitCommandResponse(
                session.BattleId,
                command.RequestId,
                SubmitCommandStatus.Rejected,
                serverCommandId,
                CreateTransientVisibleEvents(session, playerId, result.Events),
                ProjectPlayerView(session, playerId),
                result.RejectionReason);
        }

        var requesterEvents = AppendEventsForAllParticipants(session, result.Events, playerId);

        return new SubmitCommandResponse(
            session.BattleId,
            command.RequestId,
            SubmitCommandStatus.Accepted,
            serverCommandId,
            requesterEvents,
            null,
            null);
    }

    private OnlinePlayerView ProjectPlayerView(OnlineBattleSession session, PlayerId playerId)
    {
        var cursor = new ViewerStateCursor(session.State.StateVersion, session.State.EventSequence);
        if (session.TryGetCachedPlayerView(playerId, cursor, out var cachedView))
        {
            return cachedView;
        }

        var playerSide = session.PlayerSides[playerId];
        var buffer = session.PlayerViewBuffers[playerId];
        var coreView = session.Engine.CreatePlayerView(session.State);
        var canAct = coreView.CurrentActorId is { } currentActorId && session.State.GetActor(currentActorId).Side == playerSide;
        var inputToken = canAct
            ? _tokenStore.IssueInputToken(session.BattleId, playerId, cursor, session.State.StateVersion)
            : (ViewerInputRequestToken?)null;

        var legalCommands = buffer.LegalCommands;
        legalCommands.Clear();
        if (canAct && inputToken is { } issuedInputToken)
        {
            for (var i = 0; i < coreView.LegalCommands.Count; i++)
            {
                var legal = coreView.LegalCommands[i];
                var intent = new CommandIntent(legal.Type, legal.SkillId, legal.TargetActorId);
                var fingerprint = CreateLegalCommandFingerprint(legal.ActorId, intent);
                var binding = _tokenStore.IssueLegalCommandToken(
                    session.BattleId,
                    playerId,
                    cursor,
                    session.State.StateVersion,
                    issuedInputToken,
                    legal.ActorId,
                    intent,
                    fingerprint);

                legalCommands.Add(new VisibleLegalCommand(
                    binding.LegalCommandToken,
                    legal.Type,
                    legal.ActorId,
                    legal.SkillId,
                    legal.TargetActorId,
                    legal.LabelOverride,
                    legal.Description,
                    legal.MpCost,
                    legal.Priority,
                    legal.LabelKind,
                    legal.ActorName,
                    legal.TargetName,
                    legal.SkillName,
                    legal.TargetSide,
                    legal.Row));
            }
        }

        var actors = buffer.Actors;
        actors.Clear();
        for (var i = 0; i < coreView.Actors.Count; i++)
        {
            actors.Add(ProjectActor(coreView.Actors[i], playerSide));
        }

        var timeline = buffer.TimelinePreview;
        timeline.Clear();
        for (var i = 0; i < coreView.TimelinePreview.Count; i++)
        {
            var actorId = coreView.TimelinePreview[i];
            if (IsActorKnownToViewer(session, actorId, playerSide))
            {
                timeline.Add(actorId);
            }
        }

        var view = new OnlinePlayerView(
            session.BattleId,
            playerId,
            cursor,
            coreView.Phase,
            coreView.Winner,
            coreView.CurrentActorId,
            inputToken,
            actors,
            legalCommands,
            timeline,
            ToOnlineTeamResources(coreView.TeamResources));
        session.CachePlayerView(playerId, cursor, view);
        return view;
    }

    private static IReadOnlyDictionary<TeamSide, int> ToOnlineTeamResources(TeamResourceSnapshot resources)
    {
        return resources.Count == 0 ? EmptyTeamResources : resources;
    }

    private static VisibleActorView ProjectActor(ActorView actor, TeamSide viewerSide)
    {
        var hiddenOpponentReserve = actor.Side != viewerSide && !actor.IsActive;
        if (hiddenOpponentReserve)
        {
            return new VisibleActorView(
                null,
                "Unknown Reserve",
                actor.Side,
                false,
                false,
                actor.Position,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                Array.Empty<StatusView>());
        }

        return new VisibleActorView(
            actor.ActorId,
            actor.Name,
            actor.Side,
            true,
            actor.IsActive,
            actor.Position,
            actor.Hp,
            actor.MaxHp,
            actor.Mp,
            actor.MaxMp,
            actor.IsDefending,
            actor.IsAlive,
            actor.Toughness,
            actor.MaxToughness,
            actor.Energy,
            actor.MaxEnergy,
            actor.Statuses);
    }

    private VisibleEventLogBatch AppendEventsForAllParticipants(
        OnlineBattleSession session,
        EventLogBatch batch,
        PlayerId requesterPlayerId)
    {
        var requesterEvents = VisibleEventLogBatch.Empty;
        for (var i = 0; i < session.PlayerIds.Count; i++)
        {
            var playerId = session.PlayerIds[i];
            var events = AppendVisibleEvents(session, playerId, batch);
            if (playerId == requesterPlayerId)
            {
                requesterEvents = events;
            }
        }

        return requesterEvents;
    }

    private VisibleEventLogBatch AppendVisibleEvents(
        OnlineBattleSession session,
        PlayerId playerId,
        EventLogBatch batch)
    {
        if (batch.Count == 0)
        {
            return VisibleEventLogBatch.Empty;
        }

        if (!session.ViewerEventLogs.TryGetValue(playerId, out var log))
        {
            log = new List<VisibleBattleEvent>(64);
            session.ViewerEventLogs[playerId] = log;
        }

        var startIndex = log.Count;
        for (var i = 0; i < batch.Count; i++)
        {
            var ev = batch[i];
            var viewerSequence = IncrementViewerEventSequence(session, playerId);
            log.Add(new VisibleBattleEvent(
                viewerSequence,
                new ViewerEventCursor(viewerSequence),
                ev.Type,
                ev.MessageOverride,
                ev.ActorId,
                ev.TargetActorId,
                ev.Amount,
                ev.MessageKind,
                ev.ActorName,
                ev.TargetName,
                ev.SkillName,
                ev.StatusName,
                ev.CommandType,
                ev.Side,
                ev.Row));
        }

        return VisibleEventLogBatch.FromSource(log, startIndex, log.Count - startIndex);
    }

    private VisibleEventLogBatch CreateTransientVisibleEvents(
        OnlineBattleSession session,
        PlayerId playerId,
        EventLogBatch batch)
    {
        if (batch.Count == 0)
        {
            return VisibleEventLogBatch.Empty;
        }

        if (batch.Count == 1)
        {
            var ev = batch[0];
            var viewerSequence = IncrementViewerEventSequence(session, playerId);
            return VisibleEventLogBatch.One(new VisibleBattleEvent(
                viewerSequence,
                new ViewerEventCursor(viewerSequence, IsTransient: true),
                ev.Type,
                ev.MessageOverride,
                ev.ActorId,
                ev.TargetActorId,
                ev.Amount,
                ev.MessageKind,
                ev.ActorName,
                ev.TargetName,
                ev.SkillName,
                ev.StatusName,
                ev.CommandType,
                ev.Side,
                ev.Row));
        }

        var events = new List<VisibleBattleEvent>(batch.Count);
        for (var i = 0; i < batch.Count; i++)
        {
            var ev = batch[i];
            var viewerSequence = IncrementViewerEventSequence(session, playerId);
            events.Add(new VisibleBattleEvent(
                viewerSequence,
                new ViewerEventCursor(viewerSequence, IsTransient: true),
                ev.Type,
                ev.MessageOverride,
                ev.ActorId,
                ev.TargetActorId,
                ev.Amount,
                ev.MessageKind,
                ev.ActorName,
                ev.TargetName,
                ev.SkillName,
                ev.StatusName,
                ev.CommandType,
                ev.Side,
                ev.Row));
        }

        return new VisibleEventLogBatch(events);
    }

    private static VisibleEventLogBatch CreateVisibleEventsAfter(
        OnlineBattleSession session,
        PlayerId playerId,
        long afterViewerSequence)
    {
        if (!session.ViewerEventLogs.TryGetValue(playerId, out var log) || log.Count == 0)
        {
            return VisibleEventLogBatch.Empty;
        }

        var startIndex = -1;
        for (var i = 0; i < log.Count; i++)
        {
            if (log[i].ViewerSequence > afterViewerSequence)
            {
                startIndex = i;
                break;
            }
        }

        if (startIndex < 0)
        {
            return VisibleEventLogBatch.Empty;
        }

        return VisibleEventLogBatch.FromSource(log, startIndex, log.Count - startIndex);
    }

    private static bool IsActorKnownToViewer(OnlineBattleSession session, ActorId actorId, TeamSide viewerSide)
    {
        var actor = session.State.GetActor(actorId);
        return actor.Side == viewerSide || actor.IsActive;
    }

    private static bool PlayerControlsActor(OnlineBattleSession session, PlayerId playerId, ActorId actorId)
    {
        return session.PlayerSides[playerId] == session.State.GetActor(actorId).Side;
    }

    private static bool LegalCommandMatches(LegalCommand legal, ActorId actorId, CommandIntent intent)
    {
        return legal.ActorId == actorId
            && legal.Type == intent.Type
            && legal.SkillId == intent.SkillId
            && legal.TargetActorId == intent.TargetActorId;
    }

    private static ulong CreateLegalCommandFingerprint(ActorId actorId, CommandIntent intent)
    {
        var hash = FnvOffsetBasis;
        AddString(ref hash, actorId.Value);
        AddInt(ref hash, (int)intent.Type);
        AddString(ref hash, intent.SkillId?.Value ?? string.Empty);
        AddString(ref hash, intent.TargetActorId?.Value ?? string.Empty);
        AddString(ref hash, intent.SecondaryActorId?.Value ?? string.Empty);
        return hash;
    }

    private const ulong FnvOffsetBasis = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    private static void AddSeparator(ref ulong hash)
    {
        AddByte(ref hash, 0xff);
    }

    private static void AddString(ref ulong hash, string value)
    {
        AddInt(ref hash, value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            AddInt(ref hash, value[i]);
        }
    }

    private static void AddInt(ref ulong hash, int value)
    {
        unchecked
        {
            AddByte(ref hash, (byte)value);
            AddByte(ref hash, (byte)(value >> 8));
            AddByte(ref hash, (byte)(value >> 16));
            AddByte(ref hash, (byte)(value >> 24));
        }
    }

    private static void AddLong(ref ulong hash, long value)
    {
        unchecked
        {
            AddByte(ref hash, (byte)value);
            AddByte(ref hash, (byte)(value >> 8));
            AddByte(ref hash, (byte)(value >> 16));
            AddByte(ref hash, (byte)(value >> 24));
            AddByte(ref hash, (byte)(value >> 32));
            AddByte(ref hash, (byte)(value >> 40));
            AddByte(ref hash, (byte)(value >> 48));
            AddByte(ref hash, (byte)(value >> 56));
        }
    }

    private static void AddByte(ref ulong hash, byte value)
    {
        unchecked
        {
            hash ^= value;
            hash *= FnvPrime;
        }
    }

    private static ulong CreateSubmitFingerprint(CommandSubmitDto command)
    {
        var hash = FnvOffsetBasis;
        AddString(ref hash, command.BattleId);
        AddSeparator(ref hash);
        if (command.InputToken is { } inputToken)
        {
            AddLong(ref hash, inputToken.Value);
        }

        AddSeparator(ref hash);
        if (command.LegalCommandToken is { } legalCommandToken)
        {
            AddLong(ref hash, legalCommandToken.Value);
        }

        AddSeparator(ref hash);
        if (command.ClientCommandId is { } clientCommandId)
        {
            AddCommandId(ref hash, clientCommandId);
        }
        AddSeparator(ref hash);
        if (command.ClientSequence is { } clientSequence)
        {
            AddLong(ref hash, clientSequence);
        }

        if (command.Intent is { } intent)
        {
            AddSeparator(ref hash);
            AddInt(ref hash, (int)intent.Type);
            AddSeparator(ref hash);
            AddString(ref hash, intent.SkillId?.Value ?? string.Empty);
            AddSeparator(ref hash);
            AddString(ref hash, intent.TargetActorId?.Value ?? string.Empty);
            AddSeparator(ref hash);
            AddString(ref hash, intent.SecondaryActorId?.Value ?? string.Empty);
        }

        return hash;
    }

    private static void AddCommandId(ref ulong hash, CommandId commandId)
    {
        AddBool(ref hash, commandId.IsNumeric);
        AddSeparator(ref hash);
        if (commandId.IsNumeric)
        {
            AddLong(ref hash, commandId.NumericValue);
            return;
        }

        AddString(ref hash, commandId.Value);
    }

    private static void AddBool(ref ulong hash, bool value)
    {
        AddByte(ref hash, value ? (byte)1 : (byte)0);
    }

    private SubmitCommandResponse CreateRejectedResponse(
        OnlineBattleSession session,
        PlayerId playerId,
        RequestId requestId,
        string reason)
    {
        var ev = new BattleEvent(0, BattleEventType.Rejected, reason);
        return new SubmitCommandResponse(
            session.BattleId,
            requestId,
            SubmitCommandStatus.Rejected,
            null,
            CreateTransientVisibleEvents(session, playerId, EventLogBatch.One(ev)),
            ProjectPlayerView(session, playerId),
            reason);
    }

    private SubmitCommandResponse CreateResyncResponse(
        OnlineBattleSession session,
        PlayerId playerId,
        RequestId requestId,
        string reason)
    {
        return new SubmitCommandResponse(
            session.BattleId,
            requestId,
            SubmitCommandStatus.ResyncRequired,
            null,
            VisibleEventLogBatch.Empty,
            ProjectPlayerView(session, playerId),
            reason);
    }

    private static bool IsOutOfOrder(
        OnlineBattleSession session,
        PlayerId playerId,
        long? clientSequence)
    {
        return clientSequence is { } sequence
            && session.LastClientSequence.TryGetValue(playerId, out var lastSequence)
            && sequence <= lastSequence;
    }

    private static void UpdateClientSequence(
        OnlineBattleSession session,
        PlayerId playerId,
        long? clientSequence)
    {
        if (clientSequence is { } sequence)
        {
            session.LastClientSequence[playerId] = Math.Max(
                session.LastClientSequence.GetValueOrDefault(playerId),
                sequence);
        }
    }

    private static long IncrementViewerEventSequence(OnlineBattleSession session, PlayerId playerId)
    {
        var next = session.ViewerEventSequences.GetValueOrDefault(playerId) + 1;
        session.ViewerEventSequences[playerId] = next;
        return next;
    }

    private OnlineBattleSession GetSession(string battleId)
    {
        if (!_repository.TryGet(battleId, out var session))
        {
            throw new InvalidOperationException($"Battle '{battleId}' does not exist.");
        }

        return session;
    }

    private static void EnsureParticipant(OnlineBattleSession session, PlayerId playerId)
    {
        if (!session.PlayerSides.ContainsKey(playerId))
        {
            throw new InvalidOperationException($"Player '{playerId}' is not a participant of battle '{session.BattleId}'.");
        }
    }
}
