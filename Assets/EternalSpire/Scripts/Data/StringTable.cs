using System;
using System.Collections.Generic;
using UnityEngine;

namespace EternalSpire.Data
{
    [Serializable]
    public sealed class TextEntry
    {
        public string key;
        [TextArea] public string value;

        public TextEntry() { }
        public TextEntry(string key, string value) { this.key = key; this.value = value; }
    }

    /// <summary>Key -> display text (Korean). Missing keys fall back to the key itself.</summary>
    [CreateAssetMenu(menuName = "EternalSpire/String Table")]
    public sealed class StringTable : ScriptableObject
    {
        public List<TextEntry> entries = new List<TextEntry>();
        private Dictionary<string, string> lookup;

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (lookup == null)
            {
                lookup = new Dictionary<string, string>();
                foreach (TextEntry e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.key))
                        lookup[e.key] = e.value;
            }
            return lookup.TryGetValue(key, out string v) ? v : key;
        }

        public bool Contains(string key)
        {
            Get(key);
            return !string.IsNullOrEmpty(key) && lookup.ContainsKey(key);
        }

        /// <summary>Clears the lookup cache after editing entries from code.</summary>
        public void Invalidate() => lookup = null;

        private void OnValidate() => lookup = null;
    }
}
