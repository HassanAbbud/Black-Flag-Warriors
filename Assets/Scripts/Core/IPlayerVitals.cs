using System;

namespace Ahoy.Core
{
    // Zahim's one HP pool, shared by him on foot and his ship at sea: whatever hurts either comes
    // off the same bar, and hearts heal both. PlayerHealth owns it; the ship only reads it and
    // passes its hits on. A contract in Core so Ships never needs Ahoy.Player (Code Patterns rule 2).
    public interface IPlayerVitals
    {
        float Current { get; }
        float Max { get; }
        bool IsAlive { get; }

        event Action<float, float> HealthChanged;   // current, max
        event Action Died;

        // Plain HP loss with no dodge, guard, flinch or hitstop: for hits Zahim takes while he is
        // not on foot, such as cannonballs striking his ship. Reaching 0 is his death (R3).
        void Damage(float amount);
        void Heal(float amount);
    }
}
