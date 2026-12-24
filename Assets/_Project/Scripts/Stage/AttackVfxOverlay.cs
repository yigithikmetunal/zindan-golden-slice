using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Zindan.Stage
{
    public enum AttackStyle
    {
        WarriorSlash,
        MageBolt,
        ScoutArrow,
        AlchemistFlask,
        EnemyCounter
    }

    /// <summary>
    /// Screen-space UI overlay that synthesizes procedural alpha sprites at runtime
    /// and plays unscaled role-specific attack VFX without requiring external textures.
    /// </summary>
    public sealed class AttackVfxOverlay : MonoBehaviour
    {
        private readonly List<Texture2D> _proceduralTextures = new List<Texture2D>();
        private readonly List<Sprite> _proceduralSprites = new List<Sprite>();
        private readonly Dictionary<int, Coroutine> _activeRoutines = new Dictionary<int, Coroutine>();
        private readonly List<GameObject> _activeObjects = new List<GameObject>();
        private int _nextRoutineId;

        private RectTransform _overlayRect;
        private Canvas _parentCanvas;

        private Sprite _slashSprite;
        private Sprite _orbSprite;
        private Sprite _ringSprite;
        private Sprite _streakSprite;
        private Sprite _mistSprite;
        private Sprite _sparkSprite;

        private void Awake()
        {
            EnsureSpritesReady();
        }

        private void OnDisable()
        {
            ClearActiveEffects();
        }

        private void OnDestroy()
        {
            ClearActiveEffects();

            for (int i = 0; i < _proceduralSprites.Count; i++)
            {
                if (_proceduralSprites[i] != null) Destroy(_proceduralSprites[i]);
            }
            _proceduralSprites.Clear();

            for (int i = 0; i < _proceduralTextures.Count; i++)
            {
                if (_proceduralTextures[i] != null) Destroy(_proceduralTextures[i]);
            }
            _proceduralTextures.Clear();
        }

        public void PlayAttack(AttackStyle style, Vector2 fromScreenPos, Vector2 toScreenPos, bool isCritical = false)
        {
            if (!isActiveAndEnabled) return;
            EnsureSpritesReady();

            IEnumerator effectRoutine = null;
            switch (style)
            {
                case AttackStyle.WarriorSlash:
                    effectRoutine = WarriorSlashRoutine(toScreenPos, isCritical);
                    break;
                case AttackStyle.MageBolt:
                    effectRoutine = MageBoltRoutine(fromScreenPos, toScreenPos, isCritical);
                    break;
                case AttackStyle.ScoutArrow:
                    effectRoutine = ScoutArrowRoutine(fromScreenPos, toScreenPos, isCritical);
                    break;
                case AttackStyle.AlchemistFlask:
                    effectRoutine = AlchemistFlaskRoutine(fromScreenPos, toScreenPos, isCritical);
                    break;
                case AttackStyle.EnemyCounter:
                    effectRoutine = EnemyCounterRoutine(fromScreenPos, toScreenPos, isCritical);
                    break;
            }

            if (effectRoutine != null)
            {
                int id = ++_nextRoutineId;
                Coroutine routine = StartCoroutine(RunTrackedRoutine(id, effectRoutine));
                _activeRoutines[id] = routine;
            }
        }

        private IEnumerator RunTrackedRoutine(int id, IEnumerator inner)
        {
            yield return inner;
            _activeRoutines.Remove(id);
        }

        public void ClearActiveEffects()
        {
            foreach (var kv in _activeRoutines)
            {
                if (kv.Value != null) StopCoroutine(kv.Value);
            }
            _activeRoutines.Clear();

            for (int i = 0; i < _activeObjects.Count; i++)
            {
                if (_activeObjects[i] != null) Destroy(_activeObjects[i]);
            }
            _activeObjects.Clear();
        }

        private void EnsureSpritesReady()
        {
            if (_overlayRect == null) _overlayRect = transform as RectTransform;
            if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>();
            if (_slashSprite == null) _slashSprite = CreateSlashSprite(128, 128);
            if (_orbSprite == null) _orbSprite = CreateOrbSprite(64);
            if (_ringSprite == null) _ringSprite = CreateRingSprite(128);
            if (_streakSprite == null) _streakSprite = CreateStreakSprite(128, 32);
            if (_mistSprite == null) _mistSprite = CreateMistSprite(96);
            if (_sparkSprite == null) _sparkSprite = CreateSparkSprite(48);
        }

        private IEnumerator WarriorSlashRoutine(Vector2 targetScreenPos, bool isCritical)
        {
            Vector2 targetLocal = ScreenToLocal(targetScreenPos);
            float scaleMult = isCritical ? 1.38f : 1.0f;
            float baseSize = 230f * scaleMult;

            Color goldTint = isCritical
                ? new Color(1.0f, 0.96f, 0.68f, 1f)
                : new Color(0.98f, 0.84f, 0.36f, 1f);
            Color coreTint = new Color(1f, 0.98f, 0.92f, 1f);

            var slashMain = CreateVfxImage("WarriorSlash_Main", _slashSprite, goldTint, new Vector2(baseSize, baseSize));
            var slashCore = CreateVfxImage("WarriorSlash_Core", _slashSprite, coreTint, new Vector2(baseSize * 0.78f, baseSize * 0.78f));
            slashMain.rectTransform.anchoredPosition = targetLocal;
            slashCore.rectTransform.anchoredPosition = targetLocal;

            const int sparkCount = 6;
            var sparks = new Image[sparkCount];
            var sparkDirs = new Vector2[sparkCount];
            var sparkSpeeds = new float[sparkCount];
            for (int i = 0; i < sparkCount; i++)
            {
                float angleDeg = -35f + i * (155f / (sparkCount - 1)) + (i % 2 == 0 ? 12f : -14f);
                float rad = angleDeg * Mathf.Deg2Rad;
                sparkDirs[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                sparkSpeeds[i] = (140f + (i % 3) * 58f) * scaleMult;
                Color spCol = i % 2 == 0 ? coreTint : goldTint;
                float spSize = (isCritical ? 36f : 26f) * (i % 2 == 0 ? 1.1f : 0.85f);
                sparks[i] = CreateVfxImage($"WarriorSpark_{i}", _sparkSprite, spCol, new Vector2(spSize, spSize));
                sparks[i].rectTransform.anchoredPosition = targetLocal;
                sparks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            }

            float elapsed = 0f;
            float duration = isCritical ? 0.42f : 0.34f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                float rot = Mathf.Lerp(-52f, 18f, easeOut);
                float size = Mathf.Lerp(0.55f, 1.18f, easeOut);
                float alpha = t < 0.25f ? Mathf.Lerp(0.35f, 1f, t / 0.25f) : Mathf.Lerp(1f, 0f, (t - 0.25f) / 0.75f);

                slashMain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
                slashMain.rectTransform.localScale = Vector3.one * size;
                slashMain.color = new Color(goldTint.r, goldTint.g, goldTint.b, alpha);

                slashCore.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot + 5f);
                slashCore.rectTransform.localScale = Vector3.one * (size * 0.96f);
                slashCore.color = new Color(coreTint.r, coreTint.g, coreTint.b, alpha * 0.95f);

                for (int i = 0; i < sparkCount; i++)
                {
                    float dist = sparkSpeeds[i] * easeOut;
                    sparks[i].rectTransform.anchoredPosition = targetLocal + sparkDirs[i] * dist;
                    float spAlpha = Mathf.Lerp(1f, 0f, t * t);
                    Color baseC = sparks[i].color;
                    sparks[i].color = new Color(baseC.r, baseC.g, baseC.b, spAlpha);
                    sparks[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(1.1f, 0.35f, t);
                }

                yield return null;
            }

            ReleaseObject(slashMain.gameObject);
            ReleaseObject(slashCore.gameObject);
            for (int i = 0; i < sparkCount; i++) ReleaseObject(sparks[i].gameObject);
        }

        private IEnumerator MageBoltRoutine(Vector2 fromScreenPos, Vector2 toScreenPos, bool isCritical)
        {
            Vector2 fromLocal = ScreenToLocal(fromScreenPos);
            Vector2 toLocal = ScreenToLocal(toScreenPos);
            float scaleMult = isCritical ? 1.32f : 1.0f;

            Color violet = new Color(0.68f, 0.34f, 1.0f, 1f);
            Color cyan = new Color(0.28f, 0.94f, 1.0f, 1f);

            var boltOuter = CreateVfxImage("MageBolt_Outer", _orbSprite, violet, new Vector2(82f, 82f) * scaleMult);
            var boltCore = CreateVfxImage("MageBolt_Core", _orbSprite, cyan, new Vector2(44f, 44f) * scaleMult);
            var trail = CreateVfxImage("MageBolt_Trail", _streakSprite, violet, new Vector2(130f * scaleMult, 28f * scaleMult));

            Vector2 dir = (toLocal - fromLocal).sqrMagnitude > 0.01f ? (toLocal - fromLocal).normalized : Vector2.right;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            trail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

            float travelElapsed = 0f;
            float travelDuration = 0.22f;
            while (travelElapsed < travelDuration)
            {
                travelElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(travelElapsed / travelDuration);
                float eased = t * t * (3f - 2f * t);
                Vector2 pos = Vector2.Lerp(fromLocal, toLocal, eased);

                boltOuter.rectTransform.anchoredPosition = pos;
                boltCore.rectTransform.anchoredPosition = pos;
                trail.rectTransform.anchoredPosition = pos - dir * (42f * scaleMult);
                boltOuter.rectTransform.localScale = Vector3.one * (0.9f + 0.2f * Mathf.Sin(t * Mathf.PI * 5f));

                yield return null;
            }

            ReleaseObject(boltOuter.gameObject);
            ReleaseObject(boltCore.gameObject);
            ReleaseObject(trail.gameObject);

            var ringMain = CreateVfxImage("MageRing_Main", _ringSprite, cyan, new Vector2(110f, 110f) * scaleMult);
            ringMain.rectTransform.anchoredPosition = toLocal;
            Image ringOuter = null;
            if (isCritical)
            {
                ringOuter = CreateVfxImage("MageRing_Outer", _ringSprite, violet, new Vector2(145f, 145f) * scaleMult);
                ringOuter.rectTransform.anchoredPosition = toLocal;
            }

            var flash = CreateVfxImage("MageImpact_Flash", _sparkSprite, new Color(0.86f, 0.98f, 1f, 1f), new Vector2(90f, 90f) * scaleMult);
            flash.rectTransform.anchoredPosition = toLocal;

            float burstElapsed = 0f;
            float burstDuration = isCritical ? 0.40f : 0.32f;
            while (burstElapsed < burstDuration)
            {
                burstElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(burstElapsed / burstDuration);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                ringMain.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 2.15f, easeOut);
                ringMain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 90f);
                ringMain.color = new Color(cyan.r, cyan.g, cyan.b, Mathf.Lerp(1f, 0f, t));

                if (ringOuter != null)
                {
                    ringOuter.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.25f, 2.55f, easeOut);
                    ringOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 75f);
                    ringOuter.color = new Color(violet.r, violet.g, violet.b, Mathf.Lerp(0.95f, 0f, t));
                }

                flash.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.2f, 0.15f, t);
                flash.color = new Color(0.86f, 0.98f, 1f, Mathf.Lerp(1f, 0f, Mathf.Clamp01(t * 1.4f)));

                yield return null;
            }

            ReleaseObject(ringMain.gameObject);
            if (ringOuter != null) ReleaseObject(ringOuter.gameObject);
            ReleaseObject(flash.gameObject);
        }

        private IEnumerator ScoutArrowRoutine(Vector2 fromScreenPos, Vector2 toScreenPos, bool isCritical)
        {
            Vector2 fromLocal = ScreenToLocal(fromScreenPos);
            Vector2 toLocal = ScreenToLocal(toScreenPos);
            float scaleMult = isCritical ? 1.32f : 1.0f;

            Vector2 dir = (toLocal - fromLocal).sqrMagnitude > 0.01f ? (toLocal - fromLocal).normalized : Vector2.right;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            Color silver = new Color(0.86f, 0.93f, 0.98f, 1f);
            Color white = new Color(1f, 1f, 1f, 1f);

            var streak = CreateVfxImage("ScoutArrow_Streak", _streakSprite, silver, new Vector2(210f * scaleMult, 20f * scaleMult));
            streak.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

            float travelElapsed = 0f;
            float travelDuration = 0.13f;
            while (travelElapsed < travelDuration)
            {
                travelElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(travelElapsed / travelDuration);
                Vector2 pos = Vector2.Lerp(fromLocal, toLocal, t);
                streak.rectTransform.anchoredPosition = pos;
                streak.color = new Color(silver.r, silver.g, silver.b, Mathf.Lerp(0.85f, 1f, t));
                yield return null;
            }

            ReleaseObject(streak.gameObject);

            var flashMain = CreateVfxImage("ScoutHit_Flash", _sparkSprite, white, new Vector2(108f, 108f) * scaleMult);
            flashMain.rectTransform.anchoredPosition = toLocal;
            flashMain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

            var flashCross = CreateVfxImage("ScoutHit_Cross", _sparkSprite, silver, new Vector2(74f, 74f) * scaleMult);
            flashCross.rectTransform.anchoredPosition = toLocal;
            flashCross.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle + 45f);

            float hitElapsed = 0f;
            float hitDuration = isCritical ? 0.28f : 0.22f;
            while (hitElapsed < hitDuration)
            {
                hitElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(hitElapsed / hitDuration);
                float alpha = Mathf.Lerp(1f, 0f, t * t);
                flashMain.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.55f, 1f - Mathf.Pow(1f - t, 3f));
                flashMain.color = new Color(white.r, white.g, white.b, alpha);

                flashCross.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.35f, t);
                flashCross.color = new Color(silver.r, silver.g, silver.b, alpha * 0.9f);
                yield return null;
            }

            ReleaseObject(flashMain.gameObject);
            ReleaseObject(flashCross.gameObject);
        }

        private IEnumerator AlchemistFlaskRoutine(Vector2 fromScreenPos, Vector2 toScreenPos, bool isCritical)
        {
            Vector2 fromLocal = ScreenToLocal(fromScreenPos);
            Vector2 toLocal = ScreenToLocal(toScreenPos);
            float scaleMult = isCritical ? 1.34f : 1.0f;

            Color emerald = new Color(0.32f, 0.94f, 0.56f, 1f);
            Color silver = new Color(0.84f, 0.96f, 0.90f, 1f);

            var flaskOuter = CreateVfxImage("Flask_Outer", _orbSprite, emerald, new Vector2(60f, 60f) * scaleMult);
            var flaskCore = CreateVfxImage("Flask_Core", _orbSprite, silver, new Vector2(28f, 28f) * scaleMult);

            float arcHeight = Mathf.Clamp(Vector2.Distance(fromLocal, toLocal) * 0.34f, 95f, 240f);
            float travelElapsed = 0f;
            float travelDuration = 0.28f;
            while (travelElapsed < travelDuration)
            {
                travelElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(travelElapsed / travelDuration);
                Vector2 linear = Vector2.Lerp(fromLocal, toLocal, t);
                float parabola = 4f * t * (1f - t) * arcHeight;
                Vector2 pos = new Vector2(linear.x, linear.y + parabola);

                flaskOuter.rectTransform.anchoredPosition = pos;
                flaskCore.rectTransform.anchoredPosition = pos;
                flaskOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 320f);
                yield return null;
            }

            ReleaseObject(flaskOuter.gameObject);
            ReleaseObject(flaskCore.gameObject);

            const int mistCount = 5;
            var mists = new Image[mistCount];
            var mistDirs = new Vector2[mistCount];
            var mistScales = new float[mistCount];
            for (int i = 0; i < mistCount; i++)
            {
                float rad = (i * (360f / mistCount) + 18f) * Mathf.Deg2Rad;
                mistDirs[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad) * 0.72f);
                mistScales[i] = (0.85f + (i % 3) * 0.22f) * scaleMult;
                Color col = i % 2 == 0 ? emerald : silver;
                mists[i] = CreateVfxImage($"FlaskMist_{i}", _mistSprite, col, new Vector2(130f, 130f));
                mists[i].rectTransform.anchoredPosition = toLocal;
            }

            var pop = CreateVfxImage("FlaskPop_Flash", _ringSprite, silver, new Vector2(96f, 96f) * scaleMult);
            pop.rectTransform.anchoredPosition = toLocal;

            float cloudElapsed = 0f;
            float cloudDuration = isCritical ? 0.56f : 0.46f;
            while (cloudElapsed < cloudDuration)
            {
                cloudElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(cloudElapsed / cloudDuration);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                for (int i = 0; i < mistCount; i++)
                {
                    float dist = 76f * easeOut * scaleMult;
                    mists[i].rectTransform.anchoredPosition = toLocal + mistDirs[i] * dist + new Vector2(0f, 24f * t);
                    mists[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, mistScales[i] * 1.45f, easeOut);
                    Color c = mists[i].color;
                    mists[i].color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.82f, 0f, t));
                }

                pop.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.85f, easeOut);
                pop.color = new Color(silver.r, silver.g, silver.b, Mathf.Lerp(0.9f, 0f, Mathf.Clamp01(t * 1.6f)));
                yield return null;
            }

            for (int i = 0; i < mistCount; i++) ReleaseObject(mists[i].gameObject);
            ReleaseObject(pop.gameObject);
        }

        private IEnumerator EnemyCounterRoutine(Vector2 fromScreenPos, Vector2 toScreenPos, bool isCritical)
        {
            Vector2 fromLocal = ScreenToLocal(fromScreenPos);
            Vector2 toLocal = ScreenToLocal(toScreenPos);
            float scaleMult = isCritical ? 1.3f : 1.0f;

            Vector2 dir = (toLocal - fromLocal).sqrMagnitude > 0.01f ? (toLocal - fromLocal).normalized : Vector2.left;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            Color crimson = new Color(0.92f, 0.14f, 0.18f, 1f);
            Color ember = new Color(1.0f, 0.42f, 0.24f, 1f);

            var slash = CreateVfxImage("EnemyCounter_Slash", _slashSprite, crimson, new Vector2(240f, 240f) * scaleMult);
            var streak = CreateVfxImage("EnemyCounter_Streak", _streakSprite, ember, new Vector2(210f * scaleMult, 34f * scaleMult));
            streak.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);

            float elapsed = 0f;
            float duration = 0.34f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                Vector2 lungePos = Vector2.Lerp(fromLocal, toLocal, Mathf.Clamp01(t * 2.2f));
                streak.rectTransform.anchoredPosition = lungePos;
                streak.color = new Color(ember.r, ember.g, ember.b, Mathf.Lerp(0.95f, 0f, t));

                slash.rectTransform.anchoredPosition = toLocal;
                slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle + Mathf.Lerp(40f, -24f, easeOut));
                slash.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.25f, easeOut);
                float alpha = t < 0.2f ? Mathf.Lerp(0.4f, 1f, t / 0.2f) : Mathf.Lerp(1f, 0f, (t - 0.2f) / 0.8f);
                slash.color = new Color(crimson.r, crimson.g, crimson.b, alpha);

                yield return null;
            }

            ReleaseObject(slash.gameObject);
            ReleaseObject(streak.gameObject);
        }

        private Image CreateVfxImage(string name, Sprite sprite, Color color, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(transform, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            _activeObjects.Add(go);
            return img;
        }

        private void ReleaseObject(GameObject go)
        {
            if (go == null) return;
            _activeObjects.Remove(go);
            Destroy(go);
        }

        private Vector2 ScreenToLocal(Vector2 screenPos)
        {
            if (_overlayRect == null) return screenPos;

            Camera cam = null;
            if (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                cam = _parentCanvas.worldCamera;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRect, screenPos, cam, out Vector2 localPos))
            {
                return localPos;
            }
            return Vector2.zero;
        }

        private Sprite RegisterSprite(string name, Texture2D tex)
        {
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, true);
            _proceduralTextures.Add(tex);

            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name + "_Sprite";
            _proceduralSprites.Add(sprite);
            return sprite;
        }

        private Sprite CreateSlashSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    // Crescent arc along the outer edge of an offset circle
                    float dOuter = Mathf.Sqrt((nx + 0.10f) * (nx + 0.10f) + (ny + 0.08f) * (ny + 0.08f));
                    float dInner = Mathf.Sqrt((nx + 0.24f) * (nx + 0.24f) + (ny + 0.20f) * (ny + 0.20f));
                    float maskOuter = Mathf.Clamp01((0.86f - dOuter) / 0.14f);
                    float maskInner = Mathf.Clamp01((dInner - 0.72f) / 0.16f);
                    float angle = Mathf.Atan2(ny, nx);
                    float arcWindow = Mathf.Clamp01(1f - Mathf.Abs(angle - 0.55f) / 1.35f);
                    float alpha = Mathf.Pow(maskOuter * maskInner * arcWindow, 0.85f);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                    pixels[y * w + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            return RegisterSprite("ProcVfx_Slash", tex);
        }

        private Sprite CreateOrbSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float core = Mathf.Exp(-r * r * 6.5f);
                    float halo = Mathf.Clamp01(1f - r);
                    float alpha = Mathf.Clamp01(core * 0.85f + halo * halo * 0.55f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return RegisterSprite("ProcVfx_Orb", tex);
        }

        private Sprite CreateRingSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.72f) / 0.085f, 2f));
                    float angle = Mathf.Atan2(ny, nx);
                    float runeMod = 0.78f + 0.22f * Mathf.Cos(angle * 6f);
                    float innerGlow = Mathf.Exp(-Mathf.Pow((r - 0.56f) / 0.05f, 2f)) * 0.35f;
                    float alpha = Mathf.Clamp01(ring * runeMod + innerGlow);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return RegisterSprite("ProcVfx_Ring", tex);
        }

        private Sprite CreateStreakSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float tailFade = Mathf.Pow(Mathf.Clamp01(u * 1.15f), 1.8f);
                    float tipFade = Mathf.Clamp01((1f - u) / 0.14f);
                    float thickness = Mathf.Lerp(0.18f, 0.78f, u);
                    float v = Mathf.Clamp01(1f - Mathf.Abs(ny) / thickness);
                    float alpha = tailFade * tipFade * Mathf.Pow(v, 1.35f);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return RegisterSprite("ProcVfx_Streak", tex);
        }

        private Sprite CreateMistSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float lobe1 = Mathf.Exp(-((nx - 0.16f) * (nx - 0.16f) + (ny + 0.10f) * (ny + 0.10f)) * 4.2f);
                    float lobe2 = Mathf.Exp(-((nx + 0.22f) * (nx + 0.22f) + (ny - 0.12f) * (ny - 0.12f)) * 4.8f);
                    float lobe3 = Mathf.Exp(-((nx + 0.05f) * (nx + 0.05f) + (ny - 0.22f) * (ny - 0.22f)) * 5.2f);
                    float edge = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                    float alpha = Mathf.Clamp01((lobe1 + lobe2 + lobe3) * 0.45f * edge);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return RegisterSprite("ProcVfx_Mist", tex);
        }

        private Sprite CreateSparkSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    float hBar = Mathf.Clamp01(1f - ax) * Mathf.Exp(-ay * 7.5f);
                    float vBar = Mathf.Clamp01(1f - ay) * Mathf.Exp(-ax * 7.5f);
                    float center = Mathf.Exp(-(nx * nx + ny * ny) * 10f);
                    float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(hBar, vBar), center));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            return RegisterSprite("ProcVfx_Spark", tex);
        }
    }
}
