using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace W.Presentation
{
    /// <summary>
    /// 基于 Cinemachine 3.x 的 RTS 战术相机控制器：
    /// 标题界面自动环绕台儿庄运河古城；实战与单位测试场支持：
    /// - WASD / 方向键平移
    /// - 鼠标滚轮缩放距离（5.5m 贴近检视士兵装备 ~ 54m 全图俯瞰）
    /// - 鼠标中键拖动 或 Alt+左键拖动 同时自由调整水平旋转角（Yaw）与俯仰角（Pitch 15°~75°）
    /// - Q/E 旋转视角，Z/C 或 PageUp/PageDown 调整俯仰角，Home/Backspace 一键重置视角
    /// - 暂停状态下依然可自由旋转、拉近与调俯仰角观察模型与战况
    /// </summary>
    public class TacticalCameraRig : MonoBehaviour
    {
        [Header("Bounds & Speed")]
        [SerializeField] private float panSpeed = 28f;
        [SerializeField] private float yawSpeed = 80f;
        [SerializeField] private float pitchSpeed = 42f;
        [SerializeField] private float zoomSpeed = 4.2f;
        [SerializeField] private float minDistance = 5.5f;
        [SerializeField] private float maxDistance = 54f;
        [SerializeField] private float minPitchDeg = 15f;
        [SerializeField] private float maxPitchDeg = 75f;
        [SerializeField] private float defaultPitchDeg = 44f;
        [SerializeField] private float mapHalfBound = 46f;

        private Transform _focusPivot;
        private CinemachineCamera _cinemachineCamera;
        private CinemachineFollow _follow;
        private CinemachineImpulseSource _impulseSource;

        private Vector3 _targetFocus = new Vector3(0f, 0.8f, -12f);
        private float _targetDistance = 30f;
        private float _targetPitchDeg = 44f;
        private float _targetYaw;

        private float _currentDistance = 30f;
        private float _currentPitchDeg = 44f;
        private float _currentYaw;
        private bool _orbitBackdropMode = true;

        public void Configure(
            Transform focusPivot,
            CinemachineCamera cinemachineCamera,
            CinemachineFollow follow,
            CinemachineImpulseSource impulseSource)
        {
            _focusPivot = focusPivot;
            _cinemachineCamera = cinemachineCamera;
            _follow = follow;
            _impulseSource = impulseSource;
        }

        public void SetBackdropOrbit(bool orbit)
        {
            _orbitBackdropMode = orbit;
            if (!orbit)
            {
                _targetFocus = new Vector3(0f, 0.8f, -14f);
                _targetDistance = 32f;
                _targetPitchDeg = defaultPitchDeg;
                _targetYaw = 0f;
            }
        }

        public void SetArenaPreset(Vector3 focus, float distance, float pitchDeg, float yawDeg)
        {
            _orbitBackdropMode = false;
            _targetFocus = focus;
            _targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            _targetPitchDeg = Mathf.Clamp(pitchDeg, minPitchDeg, maxPitchDeg);
            _targetYaw = yawDeg;
            _currentDistance = _targetDistance;
            _currentPitchDeg = _targetPitchDeg;
            _currentYaw = _targetYaw;
            if (_focusPivot != null)
            {
                _focusPivot.position = focus;
            }
        }

        public void FocusOn(Vector3 worldPoint)
        {
            _targetFocus = new Vector3(
                Mathf.Clamp(worldPoint.x, -mapHalfBound, mapHalfBound),
                0.8f,
                Mathf.Clamp(worldPoint.z, -mapHalfBound, mapHalfBound));
        }

        public void SetPitchAndDistance(float pitchDeg, float distance)
        {
            _targetPitchDeg = Mathf.Clamp(pitchDeg, minPitchDeg, maxPitchDeg);
            _targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
        }

        public void TriggerExplosionShake(float strength = 0.65f)
        {
            if (_impulseSource != null)
            {
                _impulseSource.GenerateImpulseWithForce(strength);
            }
        }

        public Vector3 FocusPosition => _focusPivot != null ? _focusPivot.position : _targetFocus;
        public float CurrentDistance => _currentDistance;
        public float CurrentPitchDeg => _currentPitchDeg;
        public float CurrentYawDeg => _currentYaw;
        public float CurrentHeight => _currentDistance * Mathf.Sin(_currentPitchDeg * Mathf.Deg2Rad);

        private void Awake()
        {
            EnsureRigComponents();
        }

        private void EnsureRigComponents()
        {
            if (_focusPivot == null)
            {
                var found = transform.Find("CameraFocusPivot");
                if (found != null)
                {
                    _focusPivot = found;
                }
                else
                {
                    var pivotGo = new GameObject("CameraFocusPivot");
                    pivotGo.transform.SetParent(transform, false);
                    pivotGo.transform.position = _targetFocus;
                    _focusPivot = pivotGo.transform;
                }
            }

            if (_cinemachineCamera == null)
            {
                _cinemachineCamera = GetComponentInChildren<CinemachineCamera>();
            }
            if (_cinemachineCamera != null && _follow == null)
            {
                _follow = _cinemachineCamera.GetComponent<CinemachineFollow>();
            }
            if (_impulseSource == null)
            {
                _impulseSource = GetComponent<CinemachineImpulseSource>();
                if (_impulseSource == null)
                {
                    _impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();
                }
            }
        }

        private void Update()
        {
            if (_focusPivot == null || _follow == null)
            {
                EnsureRigComponents();
                if (_focusPivot == null || _follow == null) return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_orbitBackdropMode)
            {
                _targetFocus = Vector3.Lerp(_targetFocus, new Vector3(0f, 0.8f, 2f), dt * 1.5f);
                _targetDistance = Mathf.Lerp(_targetDistance, 33f, dt * 1.5f);
                _targetPitchDeg = Mathf.Lerp(_targetPitchDeg, 36f, dt * 1.5f);
                _targetYaw += 4.8f * dt;
            }
            else
            {
                // 暂停期间也允许玩家自由平移、旋转、拉近和调整俯仰角，方便检视单位与战况
                ReadRtsCameraInput(dt);
            }

            _focusPivot.position = Vector3.Lerp(_focusPivot.position, _targetFocus, Mathf.Clamp01(dt * 11f));
            _currentDistance = Mathf.Lerp(_currentDistance, _targetDistance, Mathf.Clamp01(dt * 10f));
            _currentPitchDeg = Mathf.Lerp(_currentPitchDeg, _targetPitchDeg, Mathf.Clamp01(dt * 11f));
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, Mathf.Clamp01(dt * 11f));

            float pitchRad = _currentPitchDeg * Mathf.Deg2Rad;
            float yOffset = Mathf.Max(1.0f, _currentDistance * Mathf.Sin(pitchRad));
            float horizBack = _currentDistance * Mathf.Cos(pitchRad);

            Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
            _follow.FollowOffset = yawRot * new Vector3(0f, yOffset, -horizBack);
        }

        private void ReadRtsCameraInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = Vector2.zero;
            bool altHeld = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;

                if (kb.qKey.isPressed) _targetYaw -= yawSpeed * dt;
                if (kb.eKey.isPressed) _targetYaw += yawSpeed * dt;

                // 键盘俯仰角调节：Z / PageDown 压低视角看近景，C / PageUp 抬高俯视视角
                if (kb.zKey.isPressed || kb.pageDownKey.isPressed)
                {
                    _targetPitchDeg = Mathf.Clamp(_targetPitchDeg - pitchSpeed * dt, minPitchDeg, maxPitchDeg);
                }
                if (kb.cKey.isPressed || kb.pageUpKey.isPressed)
                {
                    _targetPitchDeg = Mathf.Clamp(_targetPitchDeg + pitchSpeed * dt, minPitchDeg, maxPitchDeg);
                }

                if (kb.homeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                {
                    _targetPitchDeg = defaultPitchDeg;
                    _targetYaw = 0f;
                }
            }

            if (mouse != null && !pointerOverUi)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    float zoomStep = Mathf.Lerp(1.6f, zoomSpeed, Mathf.InverseLerp(minDistance, maxDistance, _targetDistance));
                    _targetDistance = Mathf.Clamp(_targetDistance - Mathf.Sign(scrollY) * zoomStep, minDistance, maxDistance);
                }

                // 中键拖动 或 Alt+左键拖动：水平拖转 Yaw，垂直拖调 Pitch 俯仰角（《英雄连3》标准手势）
                bool orbitDrag = mouse.middleButton.isPressed || (altHeld && mouse.leftButton.isPressed);
                if (orbitDrag)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _targetYaw += delta.x * 0.24f;
                    _targetPitchDeg = Mathf.Clamp(_targetPitchDeg - delta.y * 0.20f, minPitchDeg, maxPitchDeg);
                }
            }

            if (move.sqrMagnitude > 0.001f)
            {
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
                Vector3 fwd = yawRot * Vector3.forward;
                Vector3 right = yawRot * Vector3.right;
                float distScale = Mathf.Lerp(0.35f, 1.40f, Mathf.InverseLerp(minDistance, maxDistance, _currentDistance));
                _targetFocus += (fwd * move.y + right * move.x) * (panSpeed * distScale * dt);
                _targetFocus.x = Mathf.Clamp(_targetFocus.x, -mapHalfBound, mapHalfBound);
                _targetFocus.z = Mathf.Clamp(_targetFocus.z, -mapHalfBound, mapHalfBound);
            }
        }
    }
}
