using System;
using UnityEngine;

namespace SlotGame.Core
{
    /// <summary>
    /// Designer-facing description of one symbol: how often it lands, what three of it pay
    /// (as a multiple of the total bet per line) and which sprite represents it.
    /// </summary>
    [Serializable]
    public sealed class SymbolDefinition
    {
        public SlotSymbol symbol;
        public string displayName;
        [Min(0)] public int weight;
        [Min(0)] public int payoutMultiplier;
        public Sprite icon;
    }
}
