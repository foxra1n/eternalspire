using EternalSpire.Data;
using EternalSpire.Run;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EternalSpire.Tests
{
    /// <summary>Phase 6: ER art (hero illustrations, SD sprites, skill / weapon / material / food icons) is wired.</summary>
    public sealed class Phase6ArtTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        private static GameDatabase LoadSample()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            return db;
        }

        private static readonly string[] HeroIds = { "li_dailin", "shoichi", "eva" };

        private static readonly string[] MaterialIds = { "life_tree", "meteorite", "mithril", "force_core", "blood_pack" };

        private static readonly string[] WeaponSkillIds =
        {
            "li_weapon_d", "li_weapon_d_iron", "li_weapon_d_meteor", "li_weapon_d_legend",
            "shoichi_weapon_d", "shoichi_weapon_d_iron", "shoichi_weapon_d_meteor", "shoichi_weapon_d_legend",
            "eva_weapon_d", "eva_weapon_d_iron", "eva_weapon_d_meteor", "eva_weapon_d_legend"
        };

        private static readonly string[] HeroSkillIds =
        {
            "li_drink", "li_hoyeongak", "li_hoyeongak_2", "li_hoyeongak_3", "li_ultimate", "li_drunken_flurry", "li_booze_splash",
            "shoichi_pyori", "shoichi_q2", "shoichi_negotiation", "shoichi_biyak", "shoichi_ultimate", "shoichi_deadly_prep",
            "eva_light_triad", "eva_binding_light", "eva_ultimate"
        };

        [Test]
        public void Heroes_HavePortraitSdAndIcon()
        {
            GameDatabase db = LoadSample();
            foreach (string id in HeroIds)
            {
                CharacterDef hero = db.roster.Find(c => c != null && c.id == id);
                Assert.That(hero, Is.Not.Null, id);
                Assert.That(hero.portrait, Is.Not.Null, id + " portrait");
                Assert.That(hero.sdSprite, Is.Not.Null, id + " sdSprite");
                Assert.That(hero.icon, Is.Not.Null, id + " icon");
                Assert.That(hero.portrait, Is.Not.EqualTo(hero.sdSprite), id + " portrait should be the full illustration");
            }
        }

        [Test]
        public void Materials_HaveIcons()
        {
            GameDatabase db = LoadSample();
            foreach (string id in MaterialIds)
            {
                EvolutionMaterialDef material = db.materials.Find(m => m != null && m.id == id);
                Assert.That(material, Is.Not.Null, id);
                Assert.That(material.icon, Is.Not.Null, id + " icon");
            }
        }

        [Test]
        public void Food_HasIcon()
        {
            GameDatabase db = LoadSample();
            ConsumableDef food = db.consumables.Find(c => c != null && c.kind == ConsumableKind.Food);
            Assert.That(food, Is.Not.Null);
            Assert.That(food.icon, Is.Not.Null, food.id + " icon");
        }

        [Test]
        public void WeaponSkillCards_HaveArt()
        {
            GameDatabase db = LoadSample();
            foreach (string id in WeaponSkillIds)
            {
                CardDef card = db.FindCard(id);
                Assert.That(card, Is.Not.Null, id);
                Assert.That(card.art, Is.Not.Null, id + " art");
            }
        }

        [Test]
        public void HeroSkillCards_AndUpgrades_HaveArt()
        {
            GameDatabase db = LoadSample();
            foreach (string id in HeroSkillIds)
            {
                CardDef card = db.FindCard(id);
                Assert.That(card, Is.Not.Null, id);
                Assert.That(card.art, Is.Not.Null, id + " art");
                if (card.upgraded != null)
                    Assert.That(card.upgraded.art, Is.SameAs(card.art), id + " upgraded art");
            }
        }

        [Test]
        public void ArtTextures_ImportAsSingleSpritesWithoutMips()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/EternalSpire/Art" });
            Assert.That(guids, Is.Not.Empty);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), path);
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(path), Is.Not.Null, path);
            }
        }
    }
}
