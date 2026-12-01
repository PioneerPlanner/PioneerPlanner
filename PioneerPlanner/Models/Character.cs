
using System;

namespace PioneerPlanner.Models
{
    public class Character
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Name { get; set; } = "";

        public string ClassName { get; set; } = "HUmar";

        public string SectionId { get; set; } = "Viridia";

        public int Level { get; set; } = 1;

        public long Experience { get; set; } = 0;

        public bool IsOnline { get; set; } = false;

        public int Meseta { get; set; } = 0;

        public int PowerMaterials { get; set; } = 0;

        public int MindMaterials { get; set; } = 0;

        public int DefenseMaterials { get; set; } = 0;

        public int EvadeMaterials { get; set; } = 0;

        public int LuckMaterials { get; set; } = 0;

        public int HpMaterials { get; set; } = 0;

        public int TpMaterials { get; set; } = 0;

        public int MagDef { get; set; }
        public int MagPow { get; set; }
        public int MagDex { get; set; }
        public int MagMind { get; set; }
        public string[] UnitIds { get; set; } = new string[4];

        // Optional serialized .ppbuild goal, independent of actual character progress.
        public string? TargetBuild { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
