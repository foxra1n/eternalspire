using System;
using System.Collections.Generic;

namespace EternalSpire.Map
{
    /// <summary>One Eternal Return region a chapter takes place in.</summary>
    public sealed class ChapterRegion
    {
        public int Chapter { get; }
        /// <summary>Stable id (forest / school / lab), also the backdrop art file stem.</summary>
        public string Id { get; }
        /// <summary>String-table key for the localized region name (region.ch1 = 숲 ...).</summary>
        public string NameKey { get; }
        /// <summary>Korean display name, used when no string table is available.</summary>
        public string DefaultName { get; }

        public ChapterRegion(int chapter, string id, string defaultName)
        {
            Chapter = chapter;
            Id = id;
            NameKey = KeyFor(chapter);
            DefaultName = defaultName;
        }

        public static string KeyFor(int chapter) => $"region.ch{chapter}";

        public override string ToString() => $"Ch{Chapter} {Id} ({DefaultName})";
    }

    /// <summary>
    /// Phase 14: the 3 chapters map to Eternal Return regions — 1 숲 (Forest), 2 학교 (School), 3 연구소 (Research Center).
    /// Presentation shows the region name and the themed stage backdrop (GameDatabase.FindRegion) per chapter.
    /// </summary>
    public static class ChapterRegions
    {
        public const string Forest = "forest";
        public const string School = "school";
        public const string Lab = "lab";

        private static readonly ChapterRegion[] Regions =
        {
            new ChapterRegion(1, Forest, "숲"),
            new ChapterRegion(2, School, "학교"),
            new ChapterRegion(3, Lab, "연구소")
        };

        public static IReadOnlyList<ChapterRegion> All => Regions;

        /// <summary>Region for a chapter; chapters past the last clamp to it, below 1 clamp to chapter 1.</summary>
        public static ChapterRegion ForChapter(int chapter)
        {
            int index = Math.Max(1, Math.Min(Regions.Length, chapter)) - 1;
            return Regions[index];
        }
    }
}
