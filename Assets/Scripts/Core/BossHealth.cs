namespace Ahoy.Core
{
    // A boss whose health bar the HUD shows while it fights Zahim: a land guardian or giant
    // (BossController), the sea dragon (SeaDragonBoss) or a boss warship (EnemyShipController).
    // The boss only reports; the HUD decides what to draw (Code Patterns 2.5).
    public interface IBossHealth
    {
        string BossName { get; }
        float Health { get; }
        float MaxHealth { get; }
        bool IsAlive { get; }
        // True while it is fighting Zahim or his ship: he came inside its range and it went for him.
        bool IsEngaged { get; }
    }

    // The bosses that may show a bar, in BattleContext.Bosses (Code Patterns 2.6). A boss adds
    // itself when it enables and removes itself when it disables, as the village list does.
    public interface IBossRoster
    {
        int Count { get; }
        IBossHealth this[int index] { get; }   // indexed, so a loop never allocates an enumerator
        void Add(IBossHealth boss);
        void Remove(IBossHealth boss);
    }
}
