using System;
using System.Collections.Generic;
using System.Linq;
using EternalSpire.Run;
using UnityEngine;

namespace EternalSpire.Data
{
    /// <summary>from + material -> one of results.</summary>
    [Serializable]
    public sealed class EvolutionRule
    {
        public EquipmentDef from;
        public EvolutionMaterialDef material;
        public EquipmentDef[] results;
    }

    [CreateAssetMenu(menuName = "EternalSpire/Evolution Table")]
    public sealed class EvolutionTable : ScriptableObject
    {
        public List<EvolutionRule> rules = new List<EvolutionRule>();

        /// <summary>Possible results for evolving an item with a material; empty if no rule matches.</summary>
        public IReadOnlyList<EquipmentDef> Find(EquipmentDef from, EvolutionMaterialDef material)
        {
            if (from == null || material == null)
                return Array.Empty<EquipmentDef>();
            foreach (EvolutionRule rule in rules)
            {
                if (rule != null && rule.from == from && rule.material == material)
                    return rule.results ?? Array.Empty<EquipmentDef>();
            }
            return Array.Empty<EquipmentDef>();
        }

        public bool CanEvolve(EquipmentDef from, EvolutionMaterialDef material) => Find(from, material).Count > 0;

        /// <summary>All rules starting from this item (any material).</summary>
        public IEnumerable<EvolutionRule> RulesFrom(EquipmentDef from) =>
            rules.Where(rule => rule != null && from != null && rule.from == from);

        /// <summary>Evolves the run's equipped item with this material through RunState.TryEvolve (all gates apply).</summary>
        public EvolveFail TryEvolve(RunState run, EquipmentDef from, EvolutionMaterialDef material, out EquipmentDef result)
        {
            result = null;
            if (run == null || from == null || material == null)
                return EvolveFail.Null;
            IReadOnlyList<EquipmentDef> candidates = Find(from, material);
            if (candidates.Count == 0)
                return EvolveFail.NoValidResult;
            EvolveFail fail = run.TryEvolve(from, material.id, material.minChapter, candidates, out IEquipmentData picked);
            result = picked as EquipmentDef;
            return fail;
        }
    }
}
