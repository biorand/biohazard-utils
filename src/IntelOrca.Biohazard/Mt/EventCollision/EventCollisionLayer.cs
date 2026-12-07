using System;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.EventCollision
{
    /// <summary>
    /// The four <c>rEventCollision</c> (<c>.evc2</c>) collision layers loaded per room in
    /// Resident Evil 0 HD (<c>cRoom + 0x9904..0x9910</c> in <c>re0hd.exe</c>).
    /// </summary>
    public enum EventCollisionLayer
    {
        /// <summary>
        /// <c>*b.evc2</c> (engine slot 0): interactive, examine, item-use, walk-through, and door trigger volumes.
        /// </summary>
        Event = 0,

        /// <summary>
        /// <c>*c.evc2</c> (engine slot 1): camera-cut switching zones (<c>0x53F7A0</c>, <c>0x53F950</c>)
        /// and Hookshot <c>cond=30</c> zone checks (<c>0x566600</c>).
        /// </summary>
        Camera = 1,

        /// <summary>
        /// <c>*d.evc2</c> (engine slot 2): surface/footstep material override zones (<c>0x514A51</c>, <c>0x515B71</c>).
        /// </summary>
        Footstep = 2,

        /// <summary>
        /// <c>*f.evc2</c> (engine slot 3): no-drop exclusion zones consulted when placing dropped items (<c>0x4DEAF0</c>, <c>0x5E3960</c>).
        /// </summary>
        NoDrop = 3,
    }

    /// <summary>
    /// Helpers for mapping <see cref="EventCollisionLayer"/> values to shipped <c>.evc2</c> filename suffixes.
    /// </summary>
    public static class EventCollisionLayers
    {
        private static readonly EventCollisionLayer[] s_all =
        {
            EventCollisionLayer.Event,
            EventCollisionLayer.Camera,
            EventCollisionLayer.Footstep,
            EventCollisionLayer.NoDrop,
        };

        public static IReadOnlyList<EventCollisionLayer> All => s_all;

        public static char GetSuffix(EventCollisionLayer layer)
        {
            switch (layer)
            {
                case EventCollisionLayer.Event: return 'b';
                case EventCollisionLayer.Camera: return 'c';
                case EventCollisionLayer.Footstep: return 'd';
                case EventCollisionLayer.NoDrop: return 'f';
                default:
                    throw new ArgumentOutOfRangeException(nameof(layer), layer, "Unknown event collision layer.");
            }
        }

        public static bool TryFromSuffix(char suffix, out EventCollisionLayer layer)
        {
            switch (char.ToLowerInvariant(suffix))
            {
                case 'b':
                    layer = EventCollisionLayer.Event;
                    return true;
                case 'c':
                    layer = EventCollisionLayer.Camera;
                    return true;
                case 'd':
                    layer = EventCollisionLayer.Footstep;
                    return true;
                case 'f':
                    layer = EventCollisionLayer.NoDrop;
                    return true;
                default:
                    layer = default;
                    return false;
            }
        }

        public static EventCollisionLayer FromSuffix(char suffix)
        {
            if (TryFromSuffix(suffix, out var layer))
                return layer;
            throw new ArgumentException($"Unknown event collision layer suffix '{suffix}'. Expected b, c, d, or f.", nameof(suffix));
        }
    }
}
