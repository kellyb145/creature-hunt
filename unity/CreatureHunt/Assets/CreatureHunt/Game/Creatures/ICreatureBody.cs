using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>What a creature looks like. CreatureView tells it how to move.</summary>
    public interface ICreatureBody
    {
        GameObject Root { get; }

        /// <summary>Its size at rest, measured from its place on the floor.</summary>
        Bounds Bounds { get; }

        /// <summary>False when a prop beside it has a shadow for both.</summary>
        bool HasShadow { set; }

        void Show(CreatureMotion motion);
    }
}
