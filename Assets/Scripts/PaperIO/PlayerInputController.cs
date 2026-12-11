using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace PaperIO
{
    /// <summary>
    /// Input System-only steering controller for the human PaperAgent.
    /// Supports both WASD / Arrow keys and smooth Mouse / Touch pointer steering.
    /// </summary>
    public class PlayerInputController : MonoBehaviour
    {
        private PaperAgent _player;
        private Camera _cam;
        private Vector2 _lastMousePos;
        private bool _pointerActive;
        private bool _hasDebugOverride;
        private Vector2 _debugSteerDir;

        public void Initialize(PaperAgent player, Camera cam)
        {
            _player = player;
            _cam = cam;
            _pointerActive = false;
            _hasDebugOverride = false;
        }

        /// <summary>
        /// Clean programmatic steering hook for virtual pads or automated verification.
        /// </summary>
        public void SetSteerDirection(Vector2 dir)
        {
            if (dir.sqrMagnitude > 0.001f)
            {
                _hasDebugOverride = true;
                _debugSteerDir = dir.normalized;
            }
            else
            {
                _hasDebugOverride = false;
            }
        }

        public void Tick()
        {
            if (_player == null || !_player.IsAlive) return;

            if (_hasDebugOverride)
            {
                _player.SetDesiredDirection(_debugSteerDir);
                return;
            }

            // 1. Keyboard steering (WASD + Arrows)
            Vector2 keyDir = Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    keyDir.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  keyDir.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyDir.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  keyDir.x -= 1f;
            }

            if (keyDir.sqrMagnitude > 0.01f)
            {
                _pointerActive = false;
                _player.SetDesiredDirection(keyDir.normalized);
                return;
            }

            // 2. Touch steering
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                Vector2 touchPos = touch.primaryTouch.position.ReadValue();
                SteerTowardScreenPoint(touchPos);
                return;
            }

            // 3. Mouse steering (drag or move inside viewport when not over UI)
            var mouse = Mouse.current;
            if (mouse != null && _cam != null)
            {
                Vector2 mPos = mouse.position.ReadValue();
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                bool moved = (mPos - _lastMousePos).sqrMagnitude > 9f;

                if (mouse.leftButton.isPressed && !overUi)
                    _pointerActive = true;
                else if (moved && !overUi && mPos.x >= 0 && mPos.y >= 0 && mPos.x <= Screen.width && mPos.y <= Screen.height)
                    _pointerActive = true;

                _lastMousePos = mPos;

                if (_pointerActive)
                    SteerTowardScreenPoint(mPos);
            }
        }

        private void SteerTowardScreenPoint(Vector2 screenPoint)
        {
            if (_cam == null || _player == null) return;
            Vector3 playerScreen = _cam.WorldToScreenPoint(_player.Position);
            Vector2 delta = screenPoint - new Vector2(playerScreen.x, playerScreen.y);
            if (delta.sqrMagnitude > 144f) // 12 px deadzone around player center
            {
                _player.SetDesiredDirection(delta.normalized);
            }
        }
    }
}
