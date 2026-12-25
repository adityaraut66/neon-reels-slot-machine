using System;
using System.Collections;
using System.Collections.Generic;
using SlotGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotGame.Game
{
    /// <summary>
    /// One reel window. Draws a vertical strip of symbol cells inside a RectMask2D and animates
    /// the strip when spinning. All motion is computed procedurally so it stays silky smooth at
    /// any frame rate (no keyframes, no physics):
    ///
    ///   accelerate (0.32 s)  -> constant cruise -> cubic ease-out deceleration (0.66 s)
    ///   -> damped spring "bounce" settle (0.42 s)
    ///
    /// Geometry: the viewport is exactly three rows tall (3 x 70 art units) and every row is a
    /// clipped "cell". A cell is 70 units tall and carries its own RectMask2D, while the symbol
    /// inside it is drawn at most 70 units tall. The cells tile the strip edge to edge, so while
    /// the strip scrolls each window row shows exactly one symbol and a symbol can never draw over
    /// a neighbouring row (the overlap a plain strip of larger sprites would produce). The strip
    /// is moved with anchoredPosition.y = +s, where s is measured in art units from the start of
    /// the strip. When s equals resultStartIndex * cellHeight the three result cells sit in the
    /// three visible rows.
    ///
    /// A streak overlay (reel_blur.png) fades in with speed to sell the motion blur, and once the
    /// reel has landed, SetWinningRows() adds pulsing gold glows and a subtle symbol bounce.
    /// </summary>
    public sealed class ReelView : MonoBehaviour
    {
        [Header("Scene wiring")]
        public RectTransform viewport;          // RectMask2D window, three rows tall
        public RectTransform strip;             // moving container of symbol cells
        public Image blurOverlay;               // translucent speed streaks
        public Image[] rowGlows = new Image[0]; // one per row, drawn behind the strip

        [Header("Symbol sprites, indexed by (int)SlotSymbol")]
        public Sprite[] symbolSprites = new Sprite[4];

        [Header("Tuning (art units)")]
        public float maxSpeed = 26f;             // cruise speed in cells per second
        public float accelerateDuration = 0.32f;
        public float decelerateDuration = 0.66f;
        public float bounceAmplitude = 0.30f;    // cells
        public float bounceDuration = 0.42f;
        public float bounceFrequency = 3.3f;     // oscillations per second of the settling wobble
        public float tickSpeedThreshold = 11f;   // cells/s below which passing rows emit tick sounds
        public float symbolSize = 70f;           // drawn symbol size in art units; clamped to the row height so a symbol never spills into the next row

        /// <summary>Raised while a reel is slowing down and passes another row (argument = row counter).</summary>
        public event Action<ReelView, int> CellCrossed;

        /// <summary>Raised the moment the strip reaches its final position (before the bounce settles).</summary>
        public event Action<ReelView> Landed;

        /// <summary>Raised when the bounce has fully settled and the reel is idle again.</summary>
        public event Action<ReelView> Settled;

        public bool IsSpinning { get; private set; }

        private readonly List<Image> _cells = new List<Image>();          // the symbol images (children of the cell masks)
        private readonly List<RectTransform> _cellRects = new List<RectTransform>(); // the clipped row cells
        private readonly Image[] _rowCells = new Image[3];
        private readonly bool[] _highlighted = new bool[3];
        private Coroutine _spinRoutine;
        private float _cellHeight = 70f;
        private float _stripWidth = 108f;
        private bool _landed;
        private bool _anyHighlighted;
        private float _pulseTime;

        private void Awake()
        {
            CacheGeometry();
            ClearHighlights();
            UpdateBlur(0f);
        }

        private void CacheGeometry()
        {
            if (viewport != null)
            {
                _cellHeight = viewport.rect.height / 3f;
                _stripWidth = viewport.rect.width;
            }

            if (_cellHeight <= 0.01f) _cellHeight = 70f;
            if (_stripWidth <= 0.01f) _stripWidth = 108f;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Shows three symbols at rest without spinning (idle reels / reset).</summary>
        public void ShowImmediate(SlotSymbol top, SlotSymbol middle, SlotSymbol bottom)
        {
            StopSpinInternal();
            CacheGeometry();
            ClearHighlights();
            SetStrip(new[] { top, middle, bottom }, 0);
            strip.anchoredPosition = Vector2.zero;
            UpdateBlur(0f);
        }

        /// <summary>
        /// Spins the strip so that the three cells starting at <paramref name="resultStartIndex"/>
        /// end up in the window. <paramref name="stripSymbols"/> must contain at least
        /// resultStartIndex + 3 symbols (plus a couple of buffer cells for the bounce).
        /// </summary>
        public void SpinTo(SlotSymbol[] stripSymbols, int resultStartIndex, float startDelay)
        {
            if (stripSymbols == null) throw new ArgumentNullException(nameof(stripSymbols));
            if (resultStartIndex < 0 || resultStartIndex + 3 > stripSymbols.Length)
            {
                throw new ArgumentException("Strip must contain the three result cells.", nameof(stripSymbols));
            }

            StopSpinInternal();
            CacheGeometry();
            ClearHighlights();
            IsSpinning = true;
            _landed = false;
            _spinRoutine = StartCoroutine(SpinRoutine(stripSymbols, resultStartIndex, Mathf.Max(0f, startDelay)));
        }

        /// <summary>
        /// Highlights the given rows as winning lines: gold glow behind the symbols and a gentle
        /// "breathing" scale on the symbols themselves. <paramref name="rowMask"/> bit 0 = top row,
        /// bit 1 = middle row, bit 2 = bottom row.
        /// </summary>
        public void SetWinningRows(int rowMask)
        {
            for (int row = 0; row < 3; row++)
            {
                _highlighted[row] = (rowMask & (1 << row)) != 0;
            }

            _anyHighlighted = _highlighted[0] || _highlighted[1] || _highlighted[2];
            _pulseTime = 0f;
            ApplyHighlightVisuals(_pulseTime);
        }

        /// <summary>Removes every winning highlight.</summary>
        public void ClearHighlights()
        {
            for (int row = 0; row < 3; row++)
            {
                _highlighted[row] = false;
            }

            _anyHighlighted = false;
            ApplyHighlightVisuals(0f);
        }

        // ------------------------------------------------------------------ strip building

        private Sprite SymbolSprite(SlotSymbol symbol)
        {
            int index = (int)symbol;
            return symbolSprites != null && index >= 0 && index < symbolSprites.Length ? symbolSprites[index] : null;
        }

        /// <summary>
        /// Makes sure there are at least <paramref name="count"/> pooled row cells. Every cell is a
        /// strip-width x row-height RectTransform with its own RectMask2D; the symbol image is a
        /// centred child whose size is clamped to the row height. The mask is what guarantees that
        /// a symbol (including its highlight pulse) is only ever visible inside its own row.
        /// </summary>
        private void EnsureCellCount(int count)
        {
            float cellHeight = _cellHeight;
            float artSize = Mathf.Clamp(symbolSize, 8f, cellHeight);

            while (_cells.Count < count)
            {
                var cellGo = new GameObject("Cell", typeof(RectTransform), typeof(RectMask2D));
                cellGo.transform.SetParent(strip, false);
                var cellRt = (RectTransform)cellGo.transform;
                cellRt.anchorMin = new Vector2(0f, 1f);
                cellRt.anchorMax = new Vector2(0f, 1f);
                cellRt.pivot = new Vector2(0.5f, 0.5f);
                cellRt.sizeDelta = new Vector2(_stripWidth, cellHeight);

                var artGo = new GameObject("Symbol", typeof(RectTransform), typeof(Image));
                artGo.transform.SetParent(cellGo.transform, false);
                var artRt = (RectTransform)artGo.transform;
                artRt.anchorMin = new Vector2(0.5f, 0.5f);
                artRt.anchorMax = new Vector2(0.5f, 0.5f);
                artRt.pivot = new Vector2(0.5f, 0.5f);
                artRt.anchoredPosition = Vector2.zero;

                var image = artGo.GetComponent<Image>();
                image.raycastTarget = false;

                _cellRects.Add(cellRt);
                _cells.Add(image);
            }

            // Layout can change between rebuilds (or symbolSize can be tweaked live): keep every
            // pooled cell and symbol in sync with the current geometry.
            for (int i = 0; i < _cells.Count; i++)
            {
                _cellRects[i].sizeDelta = new Vector2(_stripWidth, cellHeight);
                ((RectTransform)_cells[i].transform).sizeDelta = new Vector2(artSize, artSize);
            }
        }

        /// <summary>Fills the pooled cells with the given symbols, positioned from the top of the strip.</summary>
        private void SetStrip(SlotSymbol[] symbols, int resultStartIndex)
        {
            EnsureCellCount(symbols.Length);
            strip.sizeDelta = new Vector2(_stripWidth, symbols.Length * _cellHeight);

            for (int k = 0; k < _cells.Count; k++)
            {
                Image cell = _cells[k];
                bool used = k < symbols.Length;
                if (cell.gameObject.activeSelf != used)
                {
                    cell.gameObject.SetActive(used);
                }

                bool cellActive = used;
                if (_cellRects[k].gameObject.activeSelf != cellActive)
                {
                    _cellRects[k].gameObject.SetActive(cellActive);
                }

                if (!used)
                {
                    continue;
                }

                cell.sprite = SymbolSprite(symbols[k]);
                _cellRects[k].anchoredPosition = new Vector2(_stripWidth * 0.5f, -(k + 0.5f) * _cellHeight);
                cell.rectTransform.anchoredPosition = Vector2.zero;
                cell.rectTransform.localScale = Vector3.one; // cells are pooled: never inherit a previous highlight scale
            }

            for (int row = 0; row < 3; row++)
            {
                int index = resultStartIndex + row;
                _rowCells[row] = index >= 0 && index < symbols.Length ? _cells[index] : null;
            }
        }

        // ------------------------------------------------------------------ spin animation

        private void StopSpinInternal()
        {
            if (_spinRoutine != null)
            {
                StopCoroutine(_spinRoutine);
                _spinRoutine = null;
            }

            IsSpinning = false;
            _landed = false;
            UpdateBlur(0f);
        }

        private IEnumerator SpinRoutine(SlotSymbol[] symbols, int resultStartIndex, float startDelay)
        {
            SetStrip(symbols, resultStartIndex);
            strip.anchoredPosition = Vector2.zero;

            float cellH = _cellHeight;
            float travelCells = resultStartIndex;
            float targetY = travelCells * cellH;

            // ---- build the velocity profile (in cells and seconds) --------------------------------
            float tAcc = Mathf.Max(0.01f, accelerateDuration);
            float tDec = Mathf.Max(0.01f, decelerateDuration);
            float vPeak = Mathf.Max(0.1f, maxSpeed);

            // Distance covered while ramping up (constant acceleration) and down (cubic ease-out).
            float accelDist = 0.5f * vPeak * tAcc;
            float decelDist = vPeak * tDec / 3f;

            if (accelDist + decelDist > travelCells)
            {
                // Short strip: shrink both ramps proportionally so the reel still lands exactly.
                float k = travelCells / (accelDist + decelDist);
                tAcc *= k;
                tDec *= k;
                vPeak *= k;
                accelDist = 0.5f * vPeak * tAcc;
                decelDist = vPeak * tDec / 3f;
            }

            float cruiseDist = Mathf.Max(0f, travelCells - accelDist - decelDist);
            float tCruise = cruiseDist / vPeak;
            float tDecStart = tAcc + tCruise;
            float tArrive = tDecStart + tDec;
            float tBounceEnd = tArrive + Mathf.Max(0.05f, bounceDuration);

            // ---- wait for this reel's staggered start --------------------------------------------
            float delay = startDelay;
            while (delay > 0f)
            {
                delay -= Time.deltaTime;
                yield return null;
            }

            // ---- animate -------------------------------------------------------------------------
            float time = 0f;
            int lastTickCell = -1;
            int tickCounter = 0;
            while (time < tBounceEnd)
            {
                float dt = Time.deltaTime;
                time += dt;

                float cells;
                float speedCells; // cells per second, used for blur and tick sounds

                if (time < tArrive)
                {
                    if (time < tAcc)
                    {
                        // Accelerate: constant acceleration from 0 to vPeak.
                        cells = 0.5f * (vPeak / tAcc) * time * time;
                        speedCells = (vPeak / tAcc) * time;
                    }
                    else if (time < tDecStart)
                    {
                        // Cruise at full speed.
                        cells = accelDist + vPeak * (time - tAcc);
                        speedCells = vPeak;
                    }
                    else
                    {
                        // Decelerate: cubic ease-out. p(u) = 1 - (1-u)^3, so the strip slides to a
                        // stop exactly on the result cell with zero velocity at the end.
                        float u = Mathf.Clamp01((time - tDecStart) / tDec);
                        float inv = 1f - u;
                        cells = travelCells - decelDist * inv * inv * inv;
                        speedCells = (3f * decelDist / tDec) * inv * inv;
                    }

                    // Tick sounds while the reel is visibly slowing down and passing rows.
                    if (speedCells < tickSpeedThreshold)
                    {
                        int crossed = Mathf.FloorToInt(cells);
                        if (lastTickCell < 0)
                        {
                            lastTickCell = crossed;
                        }
                        else if (crossed > lastTickCell)
                        {
                            lastTickCell = crossed;
                            CellCrossed?.Invoke(this, tickCounter++);
                        }
                    }
                }
                else
                {
                    // Bounce: a damped sine starting at zero displacement. It briefly overshoots
                    // past the stop and rings out, like a mechanical reel settling into its detent.
                    float tb = time - tArrive;
                    float lambda = Mathf.Log(50f) / Mathf.Max(0.05f, bounceDuration); // ~98% decayed by the end
                    float omega = 2f * Mathf.PI * bounceFrequency;
                    float offsetCells = -bounceAmplitude * Mathf.Exp(-lambda * tb) * Mathf.Sin(omega * tb);
                    cells = travelCells + offsetCells;
                    speedCells = 0f;
                }

                strip.anchoredPosition = new Vector2(0f, cells * cellH);
                UpdateBlur(Mathf.InverseLerp(7f, 20f, speedCells));

                if (!_landed && time >= tArrive)
                {
                    _landed = true;
                    strip.anchoredPosition = new Vector2(0f, targetY);
                    Landed?.Invoke(this);
                }

                yield return null;
            }

            // Snap to the exact resting position and finish.
            strip.anchoredPosition = new Vector2(0f, targetY);
            UpdateBlur(0f);
            _landed = true;
            IsSpinning = false;
            _spinRoutine = null;
            Settled?.Invoke(this);
        }

        private void UpdateBlur(float intensity)
        {
            if (blurOverlay == null) return;
            float alpha = Mathf.Clamp01(intensity) * 0.9f;
            Color c = blurOverlay.color;
            c.a = alpha;
            blurOverlay.color = c;
            bool visible = alpha > 0.002f;
            if (blurOverlay.gameObject.activeSelf != visible)
            {
                blurOverlay.gameObject.SetActive(visible);
            }
        }

        // ------------------------------------------------------------------ winning highlights

        private void Update()
        {
            if (!_anyHighlighted)
            {
                return;
            }

            // While the reel is still flying or bouncing its result cells are not in place yet.
            if (IsSpinning && !_landed)
            {
                return;
            }

            _pulseTime += Time.deltaTime;
            ApplyHighlightVisuals(_pulseTime);
        }

        private void ApplyHighlightVisuals(float t)
        {
            bool rowsInPlace = !IsSpinning || _landed;

            for (int row = 0; row < 3; row++)
            {
                bool on = rowsInPlace && _highlighted[row] && _rowCells[row] != null;

                if (rowGlows != null && row < rowGlows.Length && rowGlows[row] != null)
                {
                    Image glow = rowGlows[row];
                    if (glow.gameObject.activeSelf != on)
                    {
                        glow.gameObject.SetActive(on);
                    }

                    if (on)
                    {
                        float wave = 0.5f + 0.5f * Mathf.Sin(t * 7.5f + row * 0.7f);
                        glow.color = new Color(1f, 0.82f, 0.28f, 0.22f + 0.22f * wave);
                        glow.rectTransform.localScale = Vector3.one * (0.94f + 0.10f * wave);
                    }
                }

                if (_rowCells[row] != null)
                {
                    float scale = on ? 1f + 0.075f * Mathf.Sin(t * 8.5f + row * 0.6f) : 1f;
                    _rowCells[row].rectTransform.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }
    }
}
