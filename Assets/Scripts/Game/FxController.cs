using System.Collections;
using SlotGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.Game
{
    /// <summary>Visual mood of a centre-screen announcement banner.</summary>
    public enum BannerStyle
    {
        Win,
        BigWin,
        Jackpot,
        FreeSpins,
        Info,
        Lose
    }

    /// <summary>
    /// All "juice" that is not tied to a single widget: payline highlight bars, pooled coin and
    /// sparkle particles (spawned from prefabs), the announcement banner and the screen shake of
    /// the machine cabinet. Purely presentational; it never changes game state.
    /// </summary>
    public sealed class FxController : MonoBehaviour
    {
        [Header("Layers")]
        public RectTransform machineRoot;     // the cabinet; shaken on big wins (rest position is cached)
        public RectTransform particleLayer;   // full-canvas, top-most layer that owns the particle pools
        public Image[] paylineBars = new Image[3]; // top, middle, bottom bars drawn between reels and frame

        [Header("Particle prefabs (image-only UI prefabs)")]
        public GameObject coinPrefab;
        public GameObject sparklePrefab;
        public int coinPoolSize = 96;
        public int sparklePoolSize = 48;
        public float coinSize = 54f;
        public float sparkleSize = 44f;

        [Header("Banner")]
        public RectTransform bannerRoot;
        public CanvasGroup bannerGroup;
        public Image bannerGlow;
        public Text bannerTitle;
        public Text bannerAmount;

        private sealed class Particle
        {
            public RectTransform rt;
            public Image img;
            public Vector2 pos;
            public Vector2 vel;
            public float gravity;
            public float life;
            public float age;
            public float baseScale;
            public float spinPhase;
            public float spinSpeed;
            public float rotation;
            public float rotationSpeed;
            public bool active;
            public bool sparkle;
        }

        private Particle[] _coins;
        private Particle[] _sparkles;
        private readonly bool[] _paylineActive = new bool[3];
        private readonly Color[] _paylineColors = new Color[3];
        private float _paylineTime;

        private Vector2 _machineRest;
        private bool _machineOffsetApplied;
        private float _shakeTime;
        private float _shakeDuration;
        private float _shakeAmplitude;

        private Coroutine _bannerRoutine;

        private void Awake()
        {
            if (machineRoot != null)
            {
                _machineRest = machineRoot.anchoredPosition;
            }

            _coins = BuildPool(coinPrefab, coinPoolSize, false);
            _sparkles = BuildPool(sparklePrefab, sparklePoolSize, true);

            for (int i = 0; i < paylineBars.Length; i++)
            {
                if (paylineBars[i] != null)
                {
                    paylineBars[i].gameObject.SetActive(false);
                }
            }

            if (bannerRoot != null)
            {
                bannerRoot.gameObject.SetActive(false);
            }
        }

        private Particle[] BuildPool(GameObject prefab, int count, bool sparkle)
        {
            if (prefab == null || particleLayer == null)
            {
                return new Particle[0];
            }

            var pool = new Particle[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = Instantiate(prefab, particleLayer, false);
                go.name = (sparkle ? "SparkleFx_" : "CoinFx_") + i;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(sparkle ? sparkleSize : coinSize, sparkle ? sparkleSize : coinSize);
                rt.anchoredPosition = Vector2.zero;

                var img = go.GetComponent<Image>();
                if (img == null)
                {
                    img = go.AddComponent<Image>();
                }

                img.raycastTarget = false;
                go.SetActive(false);
                pool[i] = new Particle { rt = rt, img = img, sparkle = sparkle };
            }

            return pool;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdatePool(_coins, dt);
            UpdatePool(_sparkles, dt);
            UpdatePaylines(dt);
            UpdateShake(dt);
        }

        // ------------------------------------------------------------------ coordinate helpers

        /// <summary>Converts a world position (e.g. a reel viewport's centre) into particle-layer space.</summary>
        public Vector2 WorldToLayer(Vector3 worldPosition)
        {
            return particleLayer != null ? (Vector2)particleLayer.InverseTransformPoint(worldPosition) : Vector2.zero;
        }

        // ------------------------------------------------------------------ paylines

        /// <summary>Turns on the payline bars for every winning line of the outcome and clears the rest.</summary>
        public void HighlightPaylines(SpinOutcome outcome)
        {
            _paylineTime = 0f;
            for (int row = 0; row < paylineBars.Length; row++)
            {
                var line = (Payline)row;
                bool on = outcome != null && outcome.HasWinOn(line);
                _paylineActive[row] = on;
                _paylineColors[row] = new Color(1f, 0.84f, 0.32f, 1f);

                if (on)
                {
                    for (int i = 0; i < outcome.Wins.Count; i++)
                    {
                        LineWin win = outcome.Wins[i];
                        if (win.Line != line) continue;
                        if (win.IsJackpot)
                        {
                            _paylineColors[row] = new Color(1f, 0.72f, 0.2f, 1f);
                        }
                        else if (win.AwardsFreeSpins)
                        {
                            _paylineColors[row] = new Color(0.45f, 0.88f, 1f, 1f);
                        }
                    }
                }

                if (paylineBars[row] != null)
                {
                    paylineBars[row].gameObject.SetActive(on);
                    if (on)
                    {
                        paylineBars[row].color = _paylineColors[row];
                    }
                }
            }
        }

        public void ClearPaylines()
        {
            for (int row = 0; row < _paylineActive.Length; row++)
            {
                _paylineActive[row] = false;
                if (paylineBars[row] != null)
                {
                    paylineBars[row].gameObject.SetActive(false);
                }
            }
        }

        private void UpdatePaylines(float dt)
        {
            _paylineTime += dt;
            for (int row = 0; row < _paylineActive.Length; row++)
            {
                if (!_paylineActive[row] || paylineBars[row] == null) continue;
                float wave = 0.5f + 0.5f * Mathf.Sin(_paylineTime * 7f + row * 0.6f);
                Color c = _paylineColors[row];
                c.a = 0.78f + 0.22f * wave;
                paylineBars[row].color = c;
            }
        }

        // ------------------------------------------------------------------ particles

        private Particle NextFree(Particle[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (!pool[i].active)
                {
                    return pool[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Bursts coins upward from a source transform (usually a reel viewport).
        /// <paramref name="power"/> scales the launch speed; <paramref name="spread"/> widens the origin.
        /// </summary>
        public void BurstCoins(Transform source, int count, float power = 1f, float spread = 22f)
        {
            if (particleLayer == null || source == null || _coins == null) return;
            Vector2 origin = WorldToLayer(source.position);

            for (int i = 0; i < count; i++)
            {
                Particle p = NextFree(_coins);
                if (p == null) return;

                p.active = true;
                p.age = 0f;
                p.rt.gameObject.SetActive(true);
                p.pos = origin + new Vector2(Random.Range(-spread, spread), Random.Range(-spread * 0.5f, spread * 0.5f));

                // Launch in an upward fan: 60..120 degrees measured from +X (90 = straight up).
                float angle = Random.Range(60f, 120f) * Mathf.Deg2Rad;
                float speed = Random.Range(430f, 980f) * power;
                p.vel = new Vector2(Mathf.Cos(angle) * speed + Random.Range(-70f, 70f), Mathf.Sin(angle) * speed);
                p.gravity = -1700f;
                p.life = Random.Range(1.05f, 1.75f);
                p.baseScale = Random.Range(0.62f, 1.02f);
                p.spinPhase = Random.Range(0f, Mathf.PI * 2f);
                p.spinSpeed = Random.Range(8f, 15f);
                p.rotation = Random.Range(-20f, 20f);
                p.rotationSpeed = Random.Range(-160f, 160f);

                p.rt.anchoredPosition = p.pos;
                p.rt.localScale = Vector3.one * p.baseScale;
                p.rt.localRotation = Quaternion.identity;
                p.img.color = Color.white;
            }
        }

        /// <summary>Bursts sparkles outward (and slightly upward) from a source transform.</summary>
        public void BurstSparkles(Transform source, int count, float radius = 120f)
        {
            if (particleLayer == null || source == null || _sparkles == null) return;
            Vector2 origin = WorldToLayer(source.position);

            for (int i = 0; i < count; i++)
            {
                Particle p = NextFree(_sparkles);
                if (p == null) return;

                p.active = true;
                p.age = 0f;
                p.rt.gameObject.SetActive(true);

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(0.15f, 1f) * radius;
                p.pos = origin + new Vector2(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist * 0.8f);
                p.vel = new Vector2(Mathf.Cos(angle) * Random.Range(20f, 90f), Random.Range(30f, 130f));
                p.gravity = 0f;
                p.life = Random.Range(0.65f, 1.35f);
                p.baseScale = Random.Range(0.55f, 1.15f);
                p.spinPhase = Random.Range(0f, Mathf.PI * 2f);
                p.spinSpeed = Random.Range(7f, 13f);
                p.rotation = Random.Range(0f, 360f);
                p.rotationSpeed = Random.Range(-70f, 70f);

                p.rt.anchoredPosition = p.pos;
                p.rt.localScale = Vector3.one * p.baseScale;
                p.img.color = new Color(1f, 0.93f, 0.62f, 0f);
            }
        }

        private void UpdatePool(Particle[] pool, float dt)
        {
            if (pool == null) return;

            for (int i = 0; i < pool.Length; i++)
            {
                Particle p = pool[i];
                if (!p.active) continue;

                p.age += dt;
                if (p.age >= p.life)
                {
                    p.active = false;
                    p.rt.gameObject.SetActive(false);
                    continue;
                }

                float k = p.age / p.life;

                if (p.sparkle)
                {
                    // Sparkles drift upward slowly, get some drag and twinkle in size + alpha.
                    p.vel *= 1f - Mathf.Clamp01(1.8f * dt);
                    p.pos += p.vel * dt;

                    float envelope = Mathf.Sin(k * Mathf.PI); // fade in, then out
                    float twinkle = 0.55f + 0.45f * Mathf.Sin(p.spinPhase + p.age * p.spinSpeed);
                    p.rt.localScale = Vector3.one * (p.baseScale * (0.55f + 0.65f * twinkle));
                    p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rotation + p.age * p.rotationSpeed);
                    p.img.color = new Color(1f, 0.94f, 0.66f, envelope * (0.35f + 0.65f * twinkle));
                }
                else
                {
                    // Coins follow ballistic arcs, "spin" by squashing on X and fade near the end.
                    p.vel.y += p.gravity * dt;
                    p.pos += p.vel * dt;

                    float fade = Mathf.Clamp01((1f - k) / 0.22f);
                    float sx = Mathf.Cos(p.spinPhase + p.age * p.spinSpeed);
                    sx = Mathf.Sign(sx == 0f ? 1f : sx) * Mathf.Max(0.16f, Mathf.Abs(sx));
                    p.rt.localScale = new Vector3(p.baseScale * Mathf.Abs(sx), p.baseScale, 1f);
                    p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rotation + p.age * p.rotationSpeed * 0.35f);
                    p.img.color = new Color(1f, 1f, 1f, fade);
                }

                p.rt.anchoredPosition = p.pos;
            }
        }

        // ------------------------------------------------------------------ banner

        /// <summary>
        /// Shows the centre-screen announcement banner. Any previous banner is replaced.
        /// <paramref name="amount"/> may be null/empty for a title-only banner.
        /// </summary>
        public void ShowBanner(BannerStyle style, string title, string amount, float holdSeconds)
        {
            if (bannerRoot == null) return;

            if (_bannerRoutine != null)
            {
                StopCoroutine(_bannerRoutine);
                _bannerRoutine = null;
            }

            Color titleColor;
            Color amountColor;
            Color glowColor;
            switch (style)
            {
                case BannerStyle.Jackpot:
                    titleColor = new Color(1f, 0.86f, 0.28f, 1f);
                    amountColor = new Color(1f, 0.96f, 0.76f, 1f);
                    glowColor = new Color(1f, 0.70f, 0.16f, 0.62f);
                    break;
                case BannerStyle.FreeSpins:
                    titleColor = new Color(0.55f, 0.90f, 1f, 1f);
                    amountColor = new Color(0.93f, 0.97f, 1f, 1f);
                    glowColor = new Color(0.32f, 0.66f, 1f, 0.55f);
                    break;
                case BannerStyle.BigWin:
                    titleColor = new Color(1f, 0.90f, 0.45f, 1f);
                    amountColor = new Color(1f, 1f, 1f, 1f);
                    glowColor = new Color(1f, 0.72f, 0.2f, 0.55f);
                    break;
                case BannerStyle.Lose:
                    titleColor = new Color(1f, 0.58f, 0.52f, 1f);
                    amountColor = new Color(0.95f, 0.82f, 0.82f, 1f);
                    glowColor = new Color(1f, 0.30f, 0.25f, 0.42f);
                    break;
                case BannerStyle.Info:
                    titleColor = new Color(0.82f, 0.87f, 1f, 1f);
                    amountColor = new Color(1f, 1f, 1f, 1f);
                    glowColor = new Color(0.50f, 0.46f, 1f, 0.5f);
                    break;
                default:
                    titleColor = new Color(1f, 0.90f, 0.5f, 1f);
                    amountColor = new Color(1f, 1f, 1f, 1f);
                    glowColor = new Color(1f, 0.72f, 0.2f, 0.5f);
                    break;
            }

            if (bannerGlow != null) bannerGlow.color = glowColor;
            if (bannerTitle != null)
            {
                bannerTitle.text = title;
                bannerTitle.color = titleColor;
            }

            if (bannerAmount != null)
            {
                bool hasAmount = !string.IsNullOrEmpty(amount);
                bannerAmount.text = amount ?? string.Empty;
                bannerAmount.color = amountColor;
                bannerAmount.gameObject.SetActive(hasAmount);
            }

            bannerRoot.gameObject.SetActive(true);
            bannerRoot.localScale = Vector3.one;
            if (bannerGroup != null) bannerGroup.alpha = 0f;

            // Reusable legacy AnimationClip (Assets/Animations/BannerPop.anim) gives the pop-in.
            Animation anim = bannerRoot.GetComponent<Animation>();
            if (anim != null && anim.GetClip("BannerPop") != null)
            {
                anim.Play("BannerPop");
            }

            if (isActiveAndEnabled)
            {
                _bannerRoutine = StartCoroutine(BannerRoutine(Mathf.Max(0.2f, holdSeconds)));
            }
            else if (bannerGroup != null)
            {
                bannerGroup.alpha = 1f;
            }
        }

        private IEnumerator BannerRoutine(float holdSeconds)
        {
            // Fade in.
            float t = 0f;
            while (t < 0.16f)
            {
                t += Time.deltaTime;
                if (bannerGroup != null) bannerGroup.alpha = Mathf.Clamp01(t / 0.16f);
                yield return null;
            }

            if (bannerGroup != null) bannerGroup.alpha = 1f;

            // Hold.
            yield return new WaitForSeconds(holdSeconds);

            // Fade out.
            t = 0f;
            while (t < 0.28f)
            {
                t += Time.deltaTime;
                if (bannerGroup != null) bannerGroup.alpha = 1f - Mathf.Clamp01(t / 0.28f);
                yield return null;
            }

            if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);
            _bannerRoutine = null;
        }

        public void HideBanner()
        {
            if (_bannerRoutine != null)
            {
                StopCoroutine(_bannerRoutine);
                _bannerRoutine = null;
            }

            if (bannerRoot != null)
            {
                bannerRoot.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ screen shake

        /// <summary>Shakes the machine cabinet. Amplitude is in canvas pixels, duration in seconds.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (machineRoot == null || duration <= 0f) return;

            if (_shakeTime < _shakeDuration)
            {
                // Already shaking: extend with the stronger request.
                _shakeAmplitude = Mathf.Max(_shakeAmplitude, amplitude);
                _shakeDuration = Mathf.Max(_shakeDuration, duration);
            }
            else
            {
                _shakeAmplitude = amplitude;
                _shakeDuration = duration;
                _shakeTime = 0f;
            }
        }

        private void UpdateShake(float dt)
        {
            if (machineRoot == null) return;

            if (_shakeTime >= _shakeDuration)
            {
                if (_machineOffsetApplied)
                {
                    machineRoot.anchoredPosition = _machineRest;
                    _machineOffsetApplied = false;
                }

                return;
            }

            _shakeTime += dt;
            float k = 1f - Mathf.Clamp01(_shakeTime / _shakeDuration);
            Vector2 offset = Random.insideUnitCircle * (_shakeAmplitude * k * k);
            machineRoot.anchoredPosition = _machineRest + offset;
            _machineOffsetApplied = true;
        }
    }
}
