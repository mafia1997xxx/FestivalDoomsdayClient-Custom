using FesticalDoomsday.Client.Services;

namespace FesticalDoomsday.Client.Backend;

public sealed record AutoFarmComposition(ulong HeroId, ulong Hero2Id, uint TroopId, ulong TroopCount);

public static class AutoFarmCompositionPlanner
{
    public static AutoFarmComposition? Select(
        IEnumerable<HeroRecord> heroes,
        IEnumerable<TroopRecord> troops,
        IReadOnlySet<ulong> unavailableHeroes,
        IReadOnlyDictionary<uint, ulong> reservedTroops,
        ulong marchCapacity,
        ulong remainingResource,
        int targetPercent = 100,
        int maxHeroes = 2)
    {
        if (marchCapacity == 0 || remainingResource == 0)
            return null;

        var selectedHeroes = heroes
            .Where(candidate => candidate.Id != 0 && candidate.Level > 0 &&
                                !unavailableHeroes.Contains(candidate.Id))
            .OrderByDescending(candidate => candidate.BattlePower)
            .ThenByDescending(candidate => candidate.Level)
            .ThenByDescending(candidate => candidate.Star)
            .ThenBy(candidate => candidate.Id)
            .Take(Math.Clamp(maxHeroes, 1, 2))
            .ToArray();
        if (selectedHeroes.Length == 0)
            return null;

        var targetLoad = (marchCapacity / 100 * (ulong)Math.Clamp(targetPercent, 10, 100)) +
                        (marchCapacity % 100 * (ulong)Math.Clamp(targetPercent, 10, 100) / 100);
        targetLoad = Math.Min(targetLoad, remainingResource);
        if (targetLoad == 0)
            return null;

        return troops
            .Where(candidate => candidate.Id is > 0 and <= uint.MaxValue && candidate.Count > 0)
            .Select(candidate =>
            {
                var troopId = (uint)candidate.Id;
                var definition = FarmCatalog.Troop(troopId);
                var load = definition?.Load ?? 0;
                var reserved = reservedTroops.GetValueOrDefault(troopId);
                var available = candidate.Count > reserved ? candidate.Count - reserved : 0;
                var capacityCount = load == 0 ? 0 : marchCapacity / load;
                var stockCount = load == 0 ? 0 : targetLoad / load + (targetLoad % load == 0 ? 0UL : 1UL);
                var count = Math.Min(available, Math.Min(capacityCount, stockCount));
                var carried = count * load;
                return new
                {
                    TroopId = troopId,
                    Count = count,
                    Load = load,
                    Carried = carried,
                    Rank = definition?.Rank ?? 0,
                    Speed = definition?.Speed ?? 0,
                    IsVehicle = definition?.Type == FarmCatalog.VehicleType
                };
            })
            .Where(candidate => !candidate.IsVehicle && candidate.Count > 0 && candidate.Load > 0)
            .OrderByDescending(candidate => candidate.Carried)
            .ThenByDescending(candidate => candidate.Load)
            .ThenByDescending(candidate => candidate.Rank)
            .ThenByDescending(candidate => candidate.Speed)
            .ThenBy(candidate => candidate.TroopId)
            .Select(candidate => new AutoFarmComposition(
                selectedHeroes[0].Id,
                selectedHeroes.Length > 1 ? selectedHeroes[1].Id : 0,
                candidate.TroopId,
                candidate.Count))
            .FirstOrDefault();
    }
}
