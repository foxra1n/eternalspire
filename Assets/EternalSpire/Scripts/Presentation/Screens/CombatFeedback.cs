using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static EternalSpire.Presentation.UiKit;
using Object = UnityEngine.Object;

namespace EternalSpire.Presentation
{
    internal sealed class CombatFeedback
    {
        public enum Tier { None, Small, Medium, Large }
        public enum Style { Impact, LiSlashes, LiSplash, LiShockwave, ShoichiDagger, ShoichiCross, EvaBolt, EvaBeam }

        private const float ImpactDuration = 0.23f;
        private const float TraumaDecay = 1.45f;
        private static readonly Color DamageInk = new Color32(255, 125, 115, 255);
        private static readonly Color BlockInk = new Color32(128, 215, 255, 255);
        private static readonly Color Gold = new Color32(255, 222, 125, 255);
        private static readonly Color Amber = new Color32(245, 136, 45, 255);
        private static readonly Color Emerald = new Color32(65, 232, 156, 255);
        private static readonly Color Crimson = new Color32(249, 66, 95, 255);
        private static readonly Color Teal = new Color32(68, 237, 221, 255);
        private static readonly Color Silver = new Color32(216, 247, 251, 255);
        private static readonly Color Violet = new Color32(172, 101, 255, 255);
        private static readonly Color Cyan = new Color32(113, 224, 255, 255);
        private static CombatFeedback hitStopOwner;

        private readonly RectTransform battlefield;
        private readonly RectTransform layer;
        private readonly CombatFeedbackLifetime lifetime;
        private readonly Vector2 home;
        private readonly List<Transient> effects = new List<Transient>();
        private readonly List<DefeatMotion> defeats = new List<DefeatMotion>();
        private readonly Dictionary<RectTransform, Motion> motions = new Dictionary<RectTransform, Motion>();
        private readonly List<RectTransform> finishedMotions = new List<RectTransform>();
        private readonly bool reduceFlashes;
        private float trauma;
        private float shakeAge;
        private float hitStopUntil;
        private int _hitStopId;

        public CombatFeedback(RectTransform battlefield)
        {
            this.battlefield = battlefield;
            home = battlefield.anchoredPosition;
            layer = Panel(battlefield, "CombatFeedback", Color.clear).rectTransform;
            reduceFlashes = PlayerPrefs.GetInt("EternalSpire.ReduceFlashes", 0) != 0;
            lifetime = battlefield.gameObject.AddComponent<CombatFeedbackLifetime>();
            lifetime.Disabled = Clear;
        }

        public void Impact(Tier tier, Tier previous = Tier.None)
        {
            if (tier <= previous)
                return;

            trauma = Mathf.Clamp01(trauma + TraumaFor(tier) - TraumaFor(previous));
            float duration = tier == Tier.Large ? 0.09f : tier == Tier.Medium ? 0.04f : 0f;
            if (duration <= 0f || !lifetime.isActiveAndEnabled)
                return;

            hitStopUntil = Mathf.Max(hitStopUntil, Time.realtimeSinceStartup + duration);
            hitStopOwner = this;
            Time.timeScale = 0f;
            lifetime.StartCoroutine(RestoreTime(++_hitStopId));
        }

        private static float TraumaFor(Tier tier) => tier switch
        {
            Tier.Small => 0.17f,
            Tier.Medium => 0.46f,
            Tier.Large => 0.85f,
            _ => 0f
        };

        private IEnumerator RestoreTime(int id)
        {
            while (id == _hitStopId && Time.realtimeSinceStartup < hitStopUntil)
                yield return null;
            if (id == _hitStopId)
                ReleaseHitStop();
        }

        private void ReleaseHitStop()
        {
            ++_hitStopId;
            hitStopUntil = 0f;
            if (hitStopOwner == this)
            {
                hitStopOwner = null;
                Time.timeScale = 1f;
            }
        }

        public void Hit(RectTransform source, RectTransform target, int damage, int soaked, Tier tier,
            Style style, int repeat)
        {
            bool blocked = damage == 0;
            bool heavy = tier == Tier.Large;
            var color = blocked ? BlockInk : DamageInk;
            Vector2 origin = Position(target);
            Vector2 from = source ? Position(source) : origin - Vector2.right * 90f;
            Vector2 direction = (origin - from).normalized;
            if (source && source != target && repeat == 0)
                Move(source, direction * (heavy ? 19 : 11), Vector3.one);
            Move(target, direction * (blocked ? 2 : heavy ? 14 : 8),
                heavy ? new Vector3(0.78f, 1.18f, 1f) : new Vector3(0.88f, 1.10f, 1f),
                blocked ? BlockInk : new Color32(255, 168, 149, 255));

            Pop(target, blocked && soaked > 0 ? $"방어 {soaked}" : $"-{damage}", color, repeat * 0.045f);
            if (!blocked && soaked > 0)
                Pop(target, $"방어 {soaked}", BlockInk);

            switch (style)
            {
                case Style.LiSlashes:
                    SlashArcs(origin, repeat);
                    break;
                case Style.LiSplash:
                    Splash(origin, repeat);
                    break;
                case Style.LiShockwave:
                    Shockwave(origin);
                    break;
                case Style.ShoichiDagger:
                case Style.ShoichiCross:
                    Daggers(from, origin, style == Style.ShoichiCross);
                    break;
                case Style.EvaBolt:
                case Style.EvaBeam:
                    Energy(from, origin, style == Style.EvaBeam && repeat == 0, repeat);
                    break;
                default:
                    var spark = Shape("HitVfx", origin);
                    Rays(spark, blocked ? BlockInk : DamageInk, heavy ? 8 : 4, 14, heavy ? 53 : 36);
                    Add(spark.rectTransform, 0.23f, Vector2.zero, 0.65f, 1.2f);
                    break;
            }
        }

        public void SplashWave(RectTransform source, IEnumerable<RectTransform> targets)
        {
            var centers = targets.Select(Position).ToArray();
            if (centers.Length == 0)
                return;

            Vector2 from = Position(source);
            float right = centers.Max(center => center.x) + 66;
            float y = centers.Average(center => center.y) - 12;
            var center = new Vector2((from.x + right) / 2f, y);
            float half = (right - from.x) / 2f;
            var wave = Shape("LiSplashWave", center);
            wave.Stroke(new[] { new Vector2(-half, -12), new Vector2(-half * 0.45f, 1), new Vector2(0, -6),
                new Vector2(half * 0.6f, 14), new Vector2(half, 4) }, 18, WithAlpha(Emerald, 0.46f), true);
            wave.Stroke(new[] { new Vector2(-half, -22), new Vector2(0, -15),
                new Vector2(half * 0.66f, 4), new Vector2(half, 1) }, 4, Gold, true);
            Add(wave.rectTransform, 0.32f, new Vector2(20, 7), 0.76f, 1.06f);
        }

        public void Bind(RectTransform target)
        {
            var ring = Shape("EvaBindingRing", Position(target));
            Arc(ring, 54, 1.18f, 0, 360, 6, Violet);
            Arc(ring, 43, 1.18f, 0, 360, 2, Cyan);
            Rays(ring, Cyan, 6, 59, 70);
            Add(ring.rectTransform, 0.46f, Vector2.zero, 0.42f, 1.27f, pop: true);
        }

        public void Block(RectTransform target, RectTransform badge, int amount)
        {
            Vector2 origin = Position(target);
            var barrier = HudArt.Glyph(layer, "ShieldBarrier", HudSymbol.Shield,
                new Color32(44, 161, 248, 63), origin.x, origin.y + 10, 105);
            HudArt.Glyph(barrier.transform, "BarrierGlow", HudSymbol.ShieldOutline,
                new Color32(57, 166, 255, 115), 0, 0, 115);
            HudArt.Glyph(barrier.transform, "BarrierEdge", HudSymbol.ShieldOutline,
                new Color32(155, 239, 255, 255), 0, 0, 101);
            Add(barrier.rectTransform, 0.66f, Vector2.zero, 0.78f, 1.28f, pop: true);

            var emblem = Disc(layer, "ShieldEmblem", new Color32(13, 56, 97, 230), origin.x, origin.y + 4, 40);
            Disc(emblem.transform, "ShieldEmblemRim", new Color32(49, 158, 220, 214), 0, 0, 34);
            HudArt.Glyph(emblem.transform, "Shield", HudSymbol.Shield, HudArt.Cyan, 0, 0, 33);
            Add(emblem.rectTransform, 0.58f, new Vector2(0, 15), 0.48f, 1.22f, pop: true);
            Move(badge, Vector2.zero, new Vector3(1.25f, 1.2f, 1), HudArt.Cyan);
            Pop(target, $"방어 {amount}", BlockInk);
        }


        public void Heal(RectTransform target, int amount)
        {
            Pop(target, $"+{amount} HP", Emerald);
            Particles(target, "HealParticles", Emerald, Gold, 8, 43, 0.60f);
        }

        public void Buff(RectTransform target, string caption)
        {
            Pop(target, caption, Gold);
            Particles(target, "BuffParticles", Gold, Emerald, 7, 32, 0.46f);
        }

        public void Bleed(RectTransform target, int amount)
        {
            Pop(target, $"출혈 −{amount}", Crimson);
            Move(target, Vector2.zero, new Vector3(0.96f, 1.04f, 1), Crimson);
            Particles(target, "BleedDroplets", Crimson, DamageInk, 5, -24, 0.37f, HudSymbol.Drop);
            Vector2 origin = Position(target);
            var slash = PanelAt(layer, "BleedSlash", new Color32(248, 82, 116, 164), origin.x, origin.y, 49, 3);
            slash.rectTransform.localRotation = Quaternion.Euler(0, 0, 41);
            Add(slash.rectTransform, 0.23f, new Vector2(12, 13), 0.52f, 1.36f);
        }

        public void Ember(RectTransform target)
        {
            Particles(target, "DaggerEmbers", Amber, Violet, 5, 24, 0.36f);
        }

        public void Defeat(CanvasGroup group)
        {
            var rect = (RectTransform)group.transform;
            defeats.Add(new DefeatMotion { Group = group, Origin = rect.anchoredPosition });
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        private void Particles(RectTransform target, string name, Color first, Color second, int count,
            float rise, float duration, HudSymbol symbol = HudSymbol.Gem)
        {
            Vector2 origin = Position(target);
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 8;
                var particle = HudArt.Glyph(layer, name, symbol, i % 2 == 0 ? first : second,
                    origin.x + x * 0.55f, origin.y + (i % 3 - 1) * 10, 8 + i % 3 * 2);
                Add(particle.rectTransform, duration, new Vector2(x * 0.6f, rise + i % 3 * 8),
                    0.76f, 1.20f, i * 0.022f, pop: true);
            }
        }

        public void Pop(RectTransform target, string message, Color color, float delay = 0f)
        {
            if (!target)
                return;

            Vector2 origin = Position(target);
            int nearby = 0;
            foreach (var effect in effects)
                if (effect.IsPopup && effect.Age < 0.12f && Mathf.Abs(effect.Origin.x - origin.x) < 57 &&
                    Mathf.Abs(effect.Origin.y - origin.y - 31) < 11)
                    nearby++;
            float lane = nearby == 0 ? 0 : ((nearby + 1) / 2) * (nearby % 2 == 0 ? 1 : -1);
            var label = Label(layer, "DamagePopup", message, 24, color, origin.x + lane * 21, origin.y + 31,
                118, 32, FontStyle.Bold);
            label.gameObject.AddComponent<Outline>().effectColor = new Color32(15, 19, 27, 240);
            Add(label.rectTransform, 0.59f, new Vector2(lane * 8, 57 + Mathf.Abs(lane) * 4), 0.79f, 1f,
                delay, pop: true, isPopup: true);
        }

        public void Tick(float dt)
        {
            if (trauma > 0f)
            {
                trauma = Mathf.Max(0f, trauma - TraumaDecay * dt);
                shakeAge += dt;
                float shake = trauma * trauma * GameSettings.ShakeStrength;
                var offset = new Vector2(
                    13f * (0.64f * Mathf.Sin(shakeAge * 49f) + 0.36f * Mathf.Sin(shakeAge * 79f + 0.7f)),
                    8f * (0.64f * Mathf.Sin(shakeAge * 57f + 1.1f) + 0.36f * Mathf.Sin(shakeAge * 93f)));
                battlefield.anchoredPosition = home + offset * shake;
            }

            foreach (var pair in motions)
            {
                var motion = pair.Value;
                motion.Age += hitStopOwner == this ? 0f : dt;
                if (!motion.Rect || motion.Age >= ImpactDuration)
                {
                    Restore(motion);
                    finishedMotions.Add(pair.Key);
                    continue;
                }

                float t = motion.Age / ImpactDuration;
                float move = t < 0.20f ? EaseOut(t / 0.20f) : 1f - EaseOut((t - 0.20f) / 0.80f);
                motion.Rect.anchoredPosition = motion.Home + move * motion.Offset;
                motion.Rect.localScale = Vector3.LerpUnclamped(motion.Squash, motion.Scale, EaseOutBack(t));
                ApplyTint(motion, 1f - t);
            }
            foreach (var rect in finishedMotions)
                motions.Remove(rect);
            finishedMotions.Clear();

            for (int i = defeats.Count - 1; i >= 0; i--)
            {
                var motion = defeats[i];
                if (!motion.Group)
                {
                    defeats.RemoveAt(i);
                    continue;
                }
                motion.Age += dt;
                float t = Mathf.Clamp01(motion.Age / 0.30f);
                motion.Group.alpha = 1f - Mathf.SmoothStep(0, 1, t);
                ((RectTransform)motion.Group.transform).anchoredPosition = motion.Origin + Vector2.down * 19 * t;
                if (t >= 1f)
                    defeats.RemoveAt(i);
            }

            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var effect = effects[i];
                effect.Age += dt;
                float t = effect.Age / effect.Duration;
                if (t >= 1f)
                {
                    Object.Destroy(effect.Rect.gameObject);
                    effects.RemoveAt(i);
                    continue;
                }
                if (t < 0f)
                    continue;

                float ease = EaseOut(t);
                effect.Rect.anchoredPosition = effect.Origin + effect.Rise * ease;
                float scale = Mathf.LerpUnclamped(effect.From, effect.To, effect.Pop ? EaseOutBack(t) : ease);
                effect.Rect.localScale = scale * Vector3.LerpUnclamped(effect.Stretch, Vector3.one, EaseOutBack(t));
                effect.Group.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 1f, t));
            }
        }

        public void Clear()
        {
            ReleaseHitStop();
            foreach (var motion in motions.Values)
                Restore(motion);
            motions.Clear();
            foreach (var effect in effects)
                if (effect.Rect)
                    Object.Destroy(effect.Rect.gameObject);
            effects.Clear();
            foreach (var defeat in defeats)
                if (defeat.Group)
                {
                    defeat.Group.alpha = 0;
                    ((RectTransform)defeat.Group.transform).anchoredPosition = defeat.Origin;
                }
            defeats.Clear();
            battlefield.anchoredPosition = home;
            trauma = shakeAge = 0f;
        }

        private void SlashArcs(Vector2 center, int repeat)
        {
            float angle = repeat % 2 == 0 ? -72 : 104;
            var slash = Shape("LiAmberSlashes", center);
            Arc(slash, 61, 0.65f, angle, 158, 10, Amber, true);
            Arc(slash, 54, 0.62f, angle + 8, 147, 4, Gold, true);
            slash.rectTransform.localRotation = Quaternion.Euler(0, 0, repeat % 2 == 0 ? 37 : -35);
            Add(slash.rectTransform, 0.24f, new Vector2(14, 5), 0.76f, 1.21f, repeat * 0.045f);
        }

        private void Splash(Vector2 origin, int repeat)
        {
            var spray = Shape("LiEmeraldSplash", origin + new Vector2(0, -12));
            Arc(spray, 66, 0.65f, 12, 156, 11, Emerald, true);
            Arc(spray, 55, 0.61f, 22, 134, 4, Gold, true);
            for (int i = 0; i < 5; i++)
            {
                float theta = (26 + i * 32) * Mathf.Deg2Rad;
                var ray = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta) * 0.76f);
                spray.Stroke(new[] { ray * 43, ray * (74 + i % 2 * 16) }, 6, i % 2 == 0 ? Emerald : Gold, true);
            }
            Add(spray.rectTransform, 0.32f, Vector2.up * 15, 0.62f, 1.25f, repeat * 0.045f);
        }

        private void Shockwave(Vector2 origin)
        {
            var ring = Shape("LiCrimsonShockwave", origin);
            Arc(ring, 68, 0.72f, 0, 360, 14, Crimson);
            Arc(ring, 56, 0.72f, 0, 360, 4, Gold);
            Rays(ring, Gold, 10, 65, 91);
            Add(ring.rectTransform, 0.36f, Vector2.zero, 0.39f, 1.52f);
        }

        private void Daggers(Vector2 from, Vector2 origin, bool cross)
        {
            var dagger = Shape(cross ? "ShoichiCrossingDaggers" : "ShoichiDaggerStreak", origin);
            if (cross)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    dagger.Stroke(new[] { new Vector2(-96, -38 * side), new Vector2(-26, -7 * side),
                        new Vector2(83, 33 * side) }, 13, Teal, true);
                    dagger.Stroke(new[] { new Vector2(-68, -24 * side), new Vector2(-5, 3 * side),
                        new Vector2(62, 25 * side) }, 4, Silver, true);
                }
            }
            else
            {
                Vector2 delta = Vector2.ClampMagnitude(from - origin, 170);
                Vector2 normal = Vector2.Perpendicular(delta.normalized);
                dagger.Stroke(new[] { delta, delta * 0.43f + normal * 8, -delta * 0.18f }, 12, Teal, true);
                dagger.Stroke(new[] { delta * 0.75f, delta * 0.23f + normal * 5, -delta * 0.14f }, 4, Silver, true);
                dagger.Stroke(new[] { delta * 0.62f - normal * 13, delta * 0.12f - normal * 9,
                    -delta * 0.19f }, 3, Silver, true);
            }
            Add(dagger.rectTransform, 0.23f, new Vector2(10, 2), 0.84f, 1.13f);
        }

        private void Energy(Vector2 from, Vector2 target, bool beam, int repeat)
        {
            var shape = Shape(beam ? "EvaBarrageBeam" : "EvaEnergyBolt", target);
            Vector2 delta = from - target;
            Vector2 normal = Vector2.Perpendicular(delta.normalized);
            if (beam)
            {
                shape.Stroke(new[] { delta, delta * 0.67f, -delta.normalized * 40f }, 46,
                    WithAlpha(Violet, 0.54f), true);
                shape.Stroke(new[] { delta, delta * 0.76f, -delta.normalized * 26f }, 19, Violet, true);
                shape.Stroke(new[] { delta * 0.95f, delta * 0.58f, -delta.normalized * 19f }, 7, Cyan, true);
                for (int side = -1; side <= 1; side += 2)
                    shape.Stroke(new[] { delta + normal * (side * 9), delta * 0.44f + normal * (side * 25),
                        -delta.normalized * 15f }, 5, Cyan, true);
                Arc(shape, 53, 1.08f, 0, 360, 4, Violet);
                Add(shape.rectTransform, 0.33f, Vector2.zero, 0.99f, 1.02f);
            }
            else
            {
                float side = repeat % 2 == 0 ? 1f : -1f;
                var tail = Vector2.ClampMagnitude(delta, 142f);
                var elbow = tail * 0.37f + normal * 12f * side;
                Vector2[] trail = { tail, elbow, -delta.normalized * 19f };
                shape.Stroke(trail, 17, Violet, true);
                shape.Stroke(trail, 5, Cyan, true);
                Arc(shape, 28, 1f, 15, 290, 4, Violet, true);
                Add(shape.rectTransform, 0.23f, -delta.normalized * 16f, 0.84f, 1.17f, repeat * 0.045f);
            }
        }

        private CombatVfxGraphic Shape(string name, Vector2 origin)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(CombatVfxGraphic));
            node.layer = layer.gameObject.layer;
            node.transform.SetParent(layer, false);
            var shape = node.GetComponent<CombatVfxGraphic>();
            Center(shape.rectTransform, origin.x, origin.y, 128, 128);
            shape.raycastTarget = false;
            return shape;
        }

        private static void Arc(CombatVfxGraphic shape, float radius, float height, float start, float degrees,
            float width, Color color, bool taper = false)
        {
            int segments = Mathf.CeilToInt(degrees / 12f);
            var points = new Vector2[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float angle = (start + degrees * i / segments) * Mathf.Deg2Rad;
                points[i] = radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * height);
            }
            shape.Stroke(points, width, color, taper);
        }

        private static void Rays(CombatVfxGraphic shape, Color color, int count, float start, float end)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + 0.4f) * Mathf.PI * 2 / count;
                var ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                shape.Stroke(new[] { ray * start, ray * end }, 3, color, true);
            }
        }

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
        internal static float EaseOutBack(float t)
        {
            float m = t - 1f;
            return 1f + m * m * (2.70158f * m + 1.70158f);
        }

        private Vector2 Position(RectTransform target)
        {
            Vector2 offset = motions.TryGetValue(target, out var motion) ? target.anchoredPosition - motion.Home : Vector2.zero;
            return layer.InverseTransformPoint(target.parent.TransformPoint(target.localPosition - (Vector3)offset));
        }

        private void Add(RectTransform rect, float duration, Vector2 rise, float from, float to, float delay = 0f,
            bool pop = false, bool isPopup = false, Vector3 stretch = default)
        {
            if (stretch == default)
                stretch = Vector3.one;
            rect.localScale = stretch * from;
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = delay > 0f ? 0f : 1f;
            effects.Add(new Transient
            {
                Rect = rect, Group = group, Origin = rect.anchoredPosition, Age = -delay, Duration = duration,
                Rise = rise, From = from, To = to, Pop = pop, IsPopup = isPopup, Stretch = stretch
            });
        }

        private void Move(RectTransform actor, Vector2 offset, Vector3 squash, Color flash = default)
        {
            if (!motions.TryGetValue(actor, out var motion))
            {
                var graphics = actor.GetComponentsInChildren<Graphic>().Where(graphic => graphic.color.a > 0).ToArray();
                motions.Add(actor, motion = new Motion
                {
                    Rect = actor, Home = actor.anchoredPosition, Scale = actor.localScale,
                    Graphics = graphics, Colors = graphics.Select(graphic => graphic.color).ToArray()
                });
            }
            motion.Age = 0f;
            motion.Offset = offset;
            motion.Squash = Vector3.Scale(motion.Scale, squash);
            motion.Flash = flash;
            actor.localScale = motion.Squash;
            ApplyTint(motion, 1f);
        }

        private void ApplyTint(Motion motion, float strength)
        {
            for (int i = 0; i < motion.Graphics.Length; i++)
            {
                var graphic = motion.Graphics[i];
                if (graphic)
                    graphic.color = Color.Lerp(motion.Colors[i], WithAlpha(motion.Flash, motion.Colors[i].a),
                        strength * motion.Flash.a * (reduceFlashes ? 0.12f : 0.48f));
            }
        }

        private static void Restore(Motion motion)
        {
            if (!motion.Rect)
                return;
            motion.Rect.anchoredPosition = motion.Home;
            motion.Rect.localScale = motion.Scale;
            for (int i = 0; i < motion.Graphics.Length; i++)
                if (motion.Graphics[i])
                    motion.Graphics[i].color = motion.Colors[i];
        }

        private sealed class DefeatMotion
        {
            public CanvasGroup Group;
            public Vector2 Origin;
            public float Age;
        }

        private sealed class Motion
        {
            public RectTransform Rect;
            public Vector2 Home, Offset;
            public Vector3 Scale, Squash;
            public Color Flash;
            public Graphic[] Graphics;
            public Color[] Colors;
            public float Age;
        }

        private sealed class Transient
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 Origin, Rise;
            public Vector3 Stretch;
            public float Age, Duration, From, To;
            public bool Pop, IsPopup;
        }
    }

    internal sealed class CombatFeedbackLifetime : MonoBehaviour
    {
        public Action Disabled;
        private void OnDisable() => Disabled?.Invoke();
    }

    internal sealed class CombatVfxGraphic : MaskableGraphic
    {
        private readonly List<(Vector2[] Points, float Width, Color32 Color, bool Taper)> strokes =
            new List<(Vector2[], float, Color32, bool)>();


        public void Stroke(Vector2[] points, float width, Color tint, bool taper = false)
        {
            if (taper && points.Length == 2)
                points = new[] { points[0], (points[0] + points[1]) * 0.5f, points[1] };
            strokes.Add((points, width, tint, taper));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (var stroke in strokes)
            {
                int first = mesh.currentVertCount;
                int last = stroke.Points.Length - 1;
                for (int i = 0; i <= last; i++)
                {
                    Vector2 tangent = stroke.Points[Mathf.Min(last, i + 1)] - stroke.Points[Mathf.Max(0, i - 1)];
                    float width = stroke.Width;
                    if (stroke.Taper)
                    {
                        float t = (float)i / last;
                        width *= 0.06f + 0.94f * Mathf.Sin(Mathf.PI * t);
                    }
                    Vector2 edge = Vector2.Perpendicular(tangent.normalized) * (width * 0.5f);
                    mesh.AddVert(stroke.Points[i] + edge, stroke.Color, Vector2.zero);
                    mesh.AddVert(stroke.Points[i] - edge, stroke.Color, Vector2.zero);
                    if (i == 0)
                        continue;
                    int index = first + i * 2;
                    mesh.AddTriangle(index - 2, index - 1, index);
                    mesh.AddTriangle(index - 1, index + 1, index);
                }
            }
        }
    }
}
