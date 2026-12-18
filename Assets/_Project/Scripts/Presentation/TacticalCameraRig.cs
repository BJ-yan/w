using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace W.Presentation
{
    /// <summary>
    /// 基于 Cinemachine 3.x 的 RTS 战术相机控制器：
    /// 标题界面自动环绕台儿庄运河古城；对战时支持 WASD 平移、滚轮俯仰缩放、Q/E 与中键旋转，以及 Cinemachine Impulse 炮击震屏。
    /// </summary>
    public class TacticalCameraRig : MonoBehaviour
    {
        [Header("Bounds & Speed")]
        [SerializeField] private float panSpeed = 28f;
        [SerializeField] private float yawSpeed = 75f;
        [SerializeField] private float zoomSpeed = 3.5f;
        [SerializeField] private float minHeight = 14f;
        [SerializeField] private float maxHeight = 42f;
        [SerializeField] private float mapHalfBound = 44f;

        private Transform _focusPivot;
        private CinemachineCamera _cinemachineCamera;
        private CinemachineFollow _follow;
        private CinemachineImpulseSource _impulseSource;

        private Vector3 _targetFocus = new Vector3(0f, 0f, -12f);
        private float _targetHeight = 26f;
        private float _targetYaw;
        private float _currentHeight = 26f;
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
                _targetFocus = new Vector3(0f, 0f, -14f);
                _targetHeight = 26f;
                _targetYaw = 0f;
            }
        }

        public void FocusOn(Vector3 worldPoint)
        {
            _targetFocus = new Vector3(
                Mathf.Clamp(worldPoint.x, -mapHalfBound, mapHalfBound),
                0f,
                Mathf.Clamp(worldPoint.z, -mapHalfBound, mapHalfBound));
        }

        public void TriggerExplosionShake(float strength = 0.65f)
        {
            if (_impulseSource != null)
            {
                _impulseSource.GenerateImpulseWithForce(strength);
            }
        }

        public Vector3 FocusPosition => _focusPivot != null ? _focusPivot.position : _targetFocus;
        public float CurrentHeight => _currentHeight;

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

            float dt = Time.unscaledDeltaTime;
            if (_orbitBackdropMode)
            {
                _targetFocus = Vector3.Lerp(_targetFocus, new Vector3(0f, 0f, 2f), dt * 1.5f);
                _targetHeight = Mathf.Lerp(_targetHeight, 25f, dt * 1.5f);
                _targetYaw += 5.2f * dt;
            }
            else if (Time.timeScale > 0.01f)
            {
                ReadRtsCameraInput(dt);
            }

            _focusPivot.position = Vector3.Lerp(_focusPivot.position, _targetFocus, Mathf.Clamp01(dt * 9f));
            _currentHeight = Mathf.Lerp(_currentHeight, _targetHeight, Mathf.Clamp01(dt * 9f));
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, Mathf.Clamp01(dt * 10f));

            // 高度越高俯角越陡，兼顾巷战近景细节与大局视野
            float zoomT = Mathf.InverseLerp(minHeight, maxHeight, _currentHeight);
            float horizontalBack = Mathf.Lerp(14f, 30f, zoomT);
            Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
            _follow.FollowOffset = yawRot * new Vector3(0f, _currentHeight, -horizontalBack);
        }

        private void ReadRtsCameraInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = Vector2.zero;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;

                if (kb.qKey.isPressed) _targetYaw -= yawSpeed * dt;
                if (kb.eKey.isPressed) _targetYaw += yawSpeed * dt;
            }

            if (mouse != null)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _targetHeight = Mathf.Clamp(_targetHeight - Mathf.Sign(scrollY) * zoomSpeed, minHeight, maxHeight);
                }

                if (mouse.middleButton.isPressed)
                {
                    float deltaX = mouse.delta.ReadValue().x;
                    _targetYaw += deltaX * 0.22f;
                }
            }

            if (move.sqrMagnitude > 0.001f)
            {
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
                Vector3 fwd = yawRot * Vector3.forward;
                Vector3 right = yawRot * Vector3.right;
                float heightScale = Mathf.Lerp(0.75f, 1.35f, Mathf.InverseLerp(minHeight, maxHeight, _currentHeight));
                _targetFocus += (fwd * move.y + right * move.x) * (panSpeed * heightScale * dt);
                _targetFocus.x = Mathf.Clamp(_targetFocus.x, -mapHalfBound, mapHalfBound);
                _targetFocus.z = Mathf.Clamp(_targetFocus.z, -mapHalfBound, mapHalfBound);
            }
        }
    }
}
