using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotGame.UI
{
    /// <summary>
    /// Owns the modal layer: a dimming scrim plus two reusable panels.
    ///   * Paytable panel: static reference of symbols, payouts and bonus rules.
    ///   * Confirm panel: generic YES / NO dialog used for the gamble offer, the reset
    ///     confirmation and the out-of-credits bailout offer.
    /// Only one popup can be open at a time. Callers pass callbacks (onYes / onNo); the popup
    /// closes itself first and then invokes the callback, so a callback may open another popup.
    /// </summary>
    public sealed class PopupManager : MonoBehaviour
    {
        private enum PopupMode
        {
            None,
            Paytable,
            Confirm
        }

        [Header("Root")]
        public GameObject popupRoot;
        public CanvasGroup rootGroup;
        public Button scrimButton;

        [Header("Paytable panel")]
        public RectTransform paytablePanel;
        public Button paytableCloseButton;
        public Button paytableCloseIconButton;

        [Header("Confirm panel")]
        public RectTransform confirmPanel;
        public Text confirmTitle;
        public Text confirmMessage;
        public Button yesButton;
        public Button noButton;

        [Header("Animation")]
        public float popDuration = 0.22f;
        public float popStartScale = 0.82f;

        /// <summary>Raised every time the modal layer becomes fully closed (used to resume autoplay).</summary>
        public event Action Closed;

        public bool IsOpen => _mode != PopupMode.None;
        public bool IsPaytableOpen => _mode == PopupMode.Paytable;
        public bool IsConfirmOpen => _mode == PopupMode.Confirm;

        private PopupMode _mode = PopupMode.None;
        private Action _onYes;
        private Action _onNo;
        private Coroutine _showRoutine;

        private void Awake()
        {
            if (popupRoot != null) popupRoot.SetActive(false);

            if (paytableCloseButton != null) paytableCloseButton.onClick.AddListener(Hide);
            if (paytableCloseIconButton != null) paytableCloseIconButton.onClick.AddListener(Hide);
            if (scrimButton != null) scrimButton.onClick.AddListener(HandleScrimClicked);
            if (yesButton != null) yesButton.onClick.AddListener(HandleYes);
            if (noButton != null) noButton.onClick.AddListener(HandleNo);
        }

        private void OnDestroy()
        {
            if (paytableCloseButton != null) paytableCloseButton.onClick.RemoveListener(Hide);
            if (paytableCloseIconButton != null) paytableCloseIconButton.onClick.RemoveListener(Hide);
            if (scrimButton != null) scrimButton.onClick.RemoveListener(HandleScrimClicked);
            if (yesButton != null) yesButton.onClick.RemoveListener(HandleYes);
            if (noButton != null) noButton.onClick.RemoveListener(HandleNo);
        }

        // ------------------------------------------------------------------ public API

        public void ShowPaytable()
        {
            Show(PopupMode.Paytable, paytablePanel, null, null);
        }

        /// <summary>
        /// Opens the YES / NO dialog. <paramref name="onYes"/> runs when YES is clicked,
        /// <paramref name="onNo"/> when NO is clicked, the scrim is clicked or Escape is pressed.
        /// </summary>
        public void ShowConfirm(string title, string message, Action onYes, Action onNo)
        {
            if (confirmTitle != null) confirmTitle.text = title;
            if (confirmMessage != null) confirmMessage.text = message;
            Show(PopupMode.Confirm, confirmPanel, onYes, onNo);
        }

        /// <summary>Closes whichever popup is open without invoking any callback.</summary>
        public void Hide()
        {
            if (_mode == PopupMode.None && (popupRoot == null || !popupRoot.activeSelf))
            {
                return;
            }

            if (_showRoutine != null)
            {
                StopCoroutine(_showRoutine);
                _showRoutine = null;
            }

            _mode = PopupMode.None;
            _onYes = null;
            _onNo = null;

            if (popupRoot != null) popupRoot.SetActive(false);

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            Closed?.Invoke();
        }

        /// <summary>Handles the Escape key: closes the paytable or answers NO to a confirm dialog.</summary>
        public void HandleEscape()
        {
            if (_mode == PopupMode.Paytable)
            {
                Hide();
            }
            else if (_mode == PopupMode.Confirm)
            {
                HandleNo();
            }
        }

        // ------------------------------------------------------------------ internals

        private void Show(PopupMode mode, RectTransform panel, Action onYes, Action onNo)
        {
            if (popupRoot == null) return;

            if (_showRoutine != null)
            {
                StopCoroutine(_showRoutine);
                _showRoutine = null;
            }

            _mode = mode;
            _onYes = onYes;
            _onNo = onNo;

            if (paytablePanel != null) paytablePanel.gameObject.SetActive(mode == PopupMode.Paytable && panel == paytablePanel);
            if (confirmPanel != null) confirmPanel.gameObject.SetActive(mode == PopupMode.Confirm && panel == confirmPanel);

            // Bring the popup layer above everything else in the canvas.
            popupRoot.transform.SetAsLastSibling();
            popupRoot.SetActive(true);

            if (panel != null)
            {
                panel.localScale = Vector3.one * popStartScale;
            }

            if (rootGroup != null) rootGroup.alpha = 0f;

            if (isActiveAndEnabled)
            {
                _showRoutine = StartCoroutine(ShowRoutine(panel));
            }
            else
            {
                if (rootGroup != null) rootGroup.alpha = 1f;
                if (panel != null) panel.localScale = Vector3.one;
            }
        }

        private IEnumerator ShowRoutine(RectTransform panel)
        {
            float duration = Mathf.Max(0.05f, popDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                if (rootGroup != null) rootGroup.alpha = Mathf.Clamp01(u * 2.2f);
                if (panel != null)
                {
                    panel.localScale = Vector3.one * (popStartScale + (1f - popStartScale) * EaseOutBack(u));
                }

                yield return null;
            }

            if (rootGroup != null) rootGroup.alpha = 1f;
            if (panel != null) panel.localScale = Vector3.one;
            _showRoutine = null;
        }

        private static float EaseOutBack(float u)
        {
            const float overshoot = 1.7f;
            float x = u - 1f;
            return 1f + x * x * ((overshoot + 1f) * x + overshoot);
        }

        private void HandleScrimClicked()
        {
            // Tapping outside is a cancel: close the paytable, or answer NO on a confirm dialog.
            if (_mode == PopupMode.Paytable)
            {
                Hide();
            }
            else if (_mode == PopupMode.Confirm)
            {
                HandleNo();
            }
        }

        private void HandleYes()
        {
            Action callback = _onYes;
            Hide();
            callback?.Invoke();
        }

        private void HandleNo()
        {
            Action callback = _onNo;
            Hide();
            callback?.Invoke();
        }
    }
}
