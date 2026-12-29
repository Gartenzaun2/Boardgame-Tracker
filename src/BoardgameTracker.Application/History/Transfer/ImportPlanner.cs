using BoardgameTracker.Core.Names;

namespace BoardgameTracker.Application.History.Transfer;

/// <summary>
/// Plans player and group identities only for sessions missing locally. The plan can contain
/// unresolved groups for the caller to present before repeating the analysis with more decisions.
/// </summary>
/// <remarks>
/// Player IDs take precedence over names. Each imported player maps to at most one local player
/// and vice versa across the whole file. Apply all supplied mappings before evaluating groups.
/// A group with the same ID must remain compatible, whereas a name match can be split off.
/// </remarks>
/// <example>
/// If two imported groups share a player, matching that player in the second group also
/// constrains the first. Its candidate must contain the same local player.
/// </example>
public static class ImportPlanner {
    public static ImportPlan Analyze(BgtFile file, TransferSnapshot local, IReadOnlyList<GroupResolution>? resolutions = null) {
        GroupResolution[] decisions = resolutions?.ToArray() ?? [];
        BgtGameSession[] gameSessions = file.GameSessions.Where(gameSession => !local.GameSessionIds.Contains(gameSession.Id)).ToArray();
        HashSet<Guid> neededGroupIds = gameSessions.Select(gameSession => gameSession.GroupId).ToHashSet();
        BgtGroup[] groups = file.Groups.Where(group => neededGroupIds.Contains(group.Id)).OrderBy(group => group.Id).ToArray();
        HashSet<Guid> neededPlayerIds = groups.SelectMany(group => group.GroupPlayers).Select(player => player.PlayerId).ToHashSet();
        BgtPlayer[] players = file.Players.Where(player => neededPlayerIds.Contains(player.Id)).OrderBy(player => player.Id).ToArray();

        Dictionary<Guid, Guid> localPlayerIdsByImportedPlayerId = [];
        HashSet<Guid> manuallyMappedImportedPlayerIds = [];
        foreach (BgtPlayer player in players) {
            LocalPlayer? match = local.Players.SingleOrDefault(candidate => candidate.Id == player.Id)
                ?? local.Players.SingleOrDefault(candidate => EntityName.Equals(candidate.Name, player.Name));
            if (match != null)
                AddMapping(localPlayerIdsByImportedPlayerId, player.Id, match.Id);
        }

        foreach (GroupResolution decision in decisions) {
            BgtGroup importedGroup = groups.Single(group => group.Id == decision.GroupId);
            ApplyResolution(importedGroup, decision, local, localPlayerIdsByImportedPlayerId, manuallyMappedImportedPlayerIds);
        }

        List<PlannedGroup> plannedGroups = [];
        List<GroupConflict> conflicts = [];
        HashSet<string> reservedNames = new(local.Groups.Select(group => group.Name.Trim()), EntityName.Comparer);
        foreach (BgtGroup group in groups) {
            LocalGroup? candidateGroup = FindCandidateGroup(group, local);
            bool splitRequested = decisions.Any(decision => decision.GroupId == group.Id && decision.Split);
            Guid[] mappedLocalPlayerIds = group.GroupPlayers
                .Where(player => localPlayerIdsByImportedPlayerId.ContainsKey(player.PlayerId))
                .Select(player => localPlayerIdsByImportedPlayerId[player.PlayerId])
                .ToArray();

            if (candidateGroup != null && !CanMatchMembers(group, candidateGroup, mappedLocalPlayerIds, localPlayerIdsByImportedPlayerId.Values)) {
                if (candidateGroup.Id == group.Id)
                    throw new InvalidDataException("GroupIdentityConflict");

                candidateGroup = null;
            }

            if (splitRequested || candidateGroup == null) {
                string name = ReserveGroupName(group.Name.Trim(), reservedNames);
                plannedGroups.Add(new(group, group.Id, name, true));
            } else if (mappedLocalPlayerIds.Length == group.GroupPlayers.Length)
                plannedGroups.Add(new(group, candidateGroup.Id, candidateGroup.Name, false));
            else
                conflicts.Add(new(group, candidateGroup, new Dictionary<Guid, Guid>(localPlayerIdsByImportedPlayerId)));
        }

        PlannedPlayer[] plannedPlayers = players.Select(player => {
            bool hasMapping = localPlayerIdsByImportedPlayerId.TryGetValue(player.Id, out Guid localPlayerId);
            return new PlannedPlayer(player, hasMapping ? localPlayerId : player.Id, !hasMapping, manuallyMappedImportedPlayerIds.Contains(player.Id));
        }).ToArray();
        int skippedSessionCount = file.GameSessions.Length - gameSessions.Length;
        return new(file, local, decisions, plannedPlayers, plannedGroups.ToArray(), gameSessions, skippedSessionCount, conflicts.ToArray());
    }

    private static void ApplyResolution(BgtGroup importedGroup, GroupResolution decision, TransferSnapshot local, Dictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, HashSet<Guid> manuallyMappedImportedPlayerIds) {
        LocalGroup? candidateGroup = FindCandidateGroup(importedGroup, local);
        if (decision.Split) {
            if (candidateGroup?.Id == importedGroup.Id || decision.PlayerMappings.Count != 0)
                throw new InvalidDataException("InvalidResolution");
            return;
        }

        if (candidateGroup == null || candidateGroup.PlayerIds.Length != importedGroup.GroupPlayers.Length)
            throw new InvalidDataException("InvalidResolution");

        foreach ((Guid importedPlayerId, Guid localPlayerId) in decision.PlayerMappings) {
            if (!importedGroup.GroupPlayers.Any(player => player.PlayerId == importedPlayerId) || !candidateGroup.PlayerIds.Contains(localPlayerId))
                throw new InvalidDataException("InvalidResolution");

            AddMapping(localPlayerIdsByImportedPlayerId, importedPlayerId, localPlayerId);
            manuallyMappedImportedPlayerIds.Add(importedPlayerId);
        }

        if (!importedGroup.GroupPlayers.All(player => localPlayerIdsByImportedPlayerId.ContainsKey(player.PlayerId)))
            throw new InvalidDataException("InvalidResolution");

        IEnumerable<Guid> mappedLocalPlayerIds = importedGroup.GroupPlayers.Select(player => localPlayerIdsByImportedPlayerId[player.PlayerId]);
        if (!candidateGroup.PlayerIds.ToHashSet().SetEquals(mappedLocalPlayerIds))
            throw new InvalidDataException("InvalidResolution");
    }

    private static bool CanMatchMembers(BgtGroup group, LocalGroup candidateGroup, Guid[] mappedLocalPlayerIds, ICollection<Guid> allMappedLocalPlayerIds) {
        if (candidateGroup.PlayerIds.Length != group.GroupPlayers.Length)
            return false;
        if (!mappedLocalPlayerIds.All(candidateGroup.PlayerIds.Contains))
            return false;

        // A remaining member may already be bound to a different imported player in another group.
        IEnumerable<Guid> remainingPlayerIds = candidateGroup.PlayerIds.Except(mappedLocalPlayerIds);
        return remainingPlayerIds.All(playerId => !allMappedLocalPlayerIds.Contains(playerId));
    }

    private static string ReserveGroupName(string requestedName, HashSet<string> reservedNames) {
        string name = requestedName;
        int suffix = 1;
        while (!reservedNames.Add(name)) {
            string tail = suffix == 1 ? " Import" : $" Import {suffix}";
            int prefixLength = Math.Min(requestedName.Length, EntityName.MaximumLength - tail.Length);
            name = requestedName[..prefixLength] + tail;
            suffix++;
        }
        return name;
    }

    private static LocalGroup? FindCandidateGroup(BgtGroup group, TransferSnapshot local)
        => local.Groups.SingleOrDefault(candidate => candidate.Id == group.Id)
            ?? local.Groups.SingleOrDefault(candidate => EntityName.Equals(candidate.Name, group.Name) && candidate.PlayerIds.Length == group.GroupPlayers.Length);

    private static void AddMapping(Dictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, Guid importedPlayerId, Guid localPlayerId) {
        if (localPlayerIdsByImportedPlayerId.TryGetValue(importedPlayerId, out Guid existingLocalPlayerId) && existingLocalPlayerId != localPlayerId
            || localPlayerIdsByImportedPlayerId.Any(mapping => mapping.Key != importedPlayerId && mapping.Value == localPlayerId))
            throw new InvalidDataException("PlayerMappingConflict");
        localPlayerIdsByImportedPlayerId[importedPlayerId] = localPlayerId;
    }
}
