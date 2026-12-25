using SlotGame.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotGame.UI
{
    /// <summary>
    /// Small reusable "juice" component for every button: eases the button's scale up on hover,
    /// squashes it on press, plays the click sound and drops keyboard/controller selection after a
    /// click so a later Space press cannot accidentally re-trigger the last clicked button.
    /// Attach to the same GameObject as the Button (and its target Graphic).
    /// </summary>
    public sealed class UiButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public float hoverScale = 1.045f;
        public float pressScale = 0.955f;
        public float responseSpeed = 16f;
        public bool playClickSound = true;

        private Selectable _selectable;
        private float _current = 1f;
        private float _target = 1f;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private bool IsInteractable()
        {
            return _selectable == null || _selectable.IsInteractable();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (IsInteractable())
            {
                _target = hoverScale;
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _target = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsInteractable())
            {
                _target = pressScale;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _target = IsInteractable() ? hoverScale : 1f;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!IsInteractable())
            {
                return;
            }

            if (playClickSound && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayButtonClick();
            }

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void Update()
        {
            // Never leave a button enlarged after it became non-interactable (e.g. SPIN while spinning).
            if (!IsInteractable())
            {
                _target = 1f;
            }

            _current = Mathf.Lerp(_current, _target, 1f - Mathf.Exp(-responseSpeed * Time.unscaledDeltaTime));
            if (Mathf.Abs(_current - _target) < 0.0005f)
            {
                _current = _target;
            }

            transform.localScale = new Vector3(_current, _current, 1f);
        }
    }
}
