using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RoverHaven
{
    /// <summary>
    /// 统一输入层（键鼠 + 触屏，双端同套逻辑）：
    /// - 驾驶：WASD/方向键；移动端为左半屏浮动摇杆。
    /// - 视角：Q/E 或鼠标右键拖动环绕；移动端为右半屏拖动环绕。
    /// - 缩放：滚轮；移动端双指捏合。
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class GameInput : MonoBehaviour
    {
        public static GameInput Instance { get; private set; }

        [Header("灵敏度")]
        public float orbitDegreesPerPixel = 0.22f;   // 每像素拖动对应的环绕角度
        public float keyboardOrbitDegPerSec = 45f;
        public float joystickRadius = 110f;
        public float joystickDeadZone = 0.14f;

        public Vector2 Move { get; private set; }        // 归一化驾驶输入（相机相对）
        public Vector2 LookDelta { get; private set; }   // 本帧视角拖动增量（像素）
        public float ZoomDelta { get; private set; }     // 本帧缩放增量（像素，正=拉近）
        public bool JoystickActive { get; private set; }
        public Vector2 JoystickOrigin { get; private set; }
        public Vector2 JoystickPos { get; private set; }

        readonly HashSet<int> uiTouchIds = new HashSet<int>();
        int joystickFinger = -1;
        int lookFinger = -1;
        int pinchA = -1;
        int pinchB = -1;
        float pinchLastDist;
        bool mouseOrbiting;
        Vector2 lastMousePos;

        void Awake()
        {
            Instance = this;
        }

        void Update()
        {
            LookDelta = Vector2.zero;
            ZoomDelta = 0f;
            Move = Vector2.zero;

            Vector2 keyboard = ReadKeyboard();
            ReadMouse();
            ReadTouch();

            if (JoystickActive && joystickFinger != -1)
            {
                Vector2 norm = (JoystickPos - JoystickOrigin) / joystickRadius;
                float len = norm.magnitude;
                if (len < joystickDeadZone)
                {
                    norm = Vector2.zero;
                }
                else
                {
                    norm = norm / len * Mathf.Clamp01((len - joystickDeadZone) / (1f - joystickDeadZone));
                }
                Move = Vector2.ClampMagnitude(norm, 1f);
            }

            if (keyboard != Vector2.zero) Move = keyboard;   // 键盘优先于触屏摇杆
        }

        Vector2 ReadKeyboard()
        {
            Vector2 m = Vector2.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) m.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) m.y -= 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) m.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) m.x += 1f;
            m = Vector2.ClampMagnitude(m, 1f);

            float orbit = 0f;
            if (Input.GetKey(KeyCode.Q)) orbit -= 1f;
            if (Input.GetKey(KeyCode.E)) orbit += 1f;
            if (orbit != 0f)
            {
                // 折算为等效像素，供 CameraRig 按 orbitDegreesPerPixel 换算
                float px = orbit * keyboardOrbitDegPerSec / orbitDegreesPerPixel * Time.deltaTime;
                LookDelta += new Vector2(px, 0f);
            }
            return m;
        }

        void ReadMouse()
        {
            Vector2 mousePos = Input.mousePosition;

            if (Input.GetMouseButtonDown(1) && !IsPointerOverUI())
                mouseOrbiting = true;
            if (Input.GetMouseButtonUp(1))
                mouseOrbiting = false;

            if (mouseOrbiting)
                LookDelta += mousePos - lastMousePos;

            lastMousePos = mousePos;

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.001f) ZoomDelta += wheel * 120f;
        }

        void ReadTouch()
        {
            if (Input.touchCount == 0) return;

            // 双指捏合：缩放优先，挂起其他手势
            if (Input.touchCount == 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);
                if (pinchA == -1)
                {
                    pinchA = t0.fingerId;
                    pinchB = t1.fingerId;
                    pinchLastDist = Vector2.Distance(t0.position, t1.position);
                    joystickFinger = -1;
                    JoystickActive = false;
                    lookFinger = -1;
                }

                float dist = Vector2.Distance(t0.position, t1.position);
                ZoomDelta += dist - pinchLastDist;   // 分开=拉近
                pinchLastDist = dist;

                if (t0.phase == TouchPhase.Ended || t0.phase == TouchPhase.Canceled ||
                    t1.phase == TouchPhase.Ended || t1.phase == TouchPhase.Canceled)
                {
                    pinchA = pinchB = -1;
                }
                return;
            }

            if (pinchA != -1) pinchA = pinchB = -1;

            for (int i = 0; i < Input.touches.Length; i++)
            {
                Touch t = Input.touches[i];

                if (uiTouchIds.Contains(t.fingerId))
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                        uiTouchIds.Remove(t.fingerId);
                    continue;
                }

                switch (t.phase)
                {
                    case TouchPhase.Began:
                        if (IsPointerOverUI(t.fingerId))
                        {
                            uiTouchIds.Add(t.fingerId);
                        }
                        else if (t.position.x < Screen.width * 0.5f && joystickFinger == -1)
                        {
                            joystickFinger = t.fingerId;
                            JoystickActive = true;
                            JoystickOrigin = t.position;
                            JoystickPos = t.position;
                        }
                        else if (lookFinger == -1)
                        {
                            lookFinger = t.fingerId;
                        }
                        break;

                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (t.fingerId == joystickFinger) JoystickPos = t.position;
                        else if (t.fingerId == lookFinger) LookDelta += t.deltaPosition;
                        break;

                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        if (t.fingerId == joystickFinger)
                        {
                            joystickFinger = -1;
                            JoystickActive = false;
                        }
                        else if (t.fingerId == lookFinger)
                        {
                            lookFinger = -1;
                        }
                        break;
                }
            }
        }

        static bool IsPointerOverUI(int fingerId = -1)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            return fingerId < 0 ? es.IsPointerOverGameObject() : es.IsPointerOverGameObject(fingerId);
        }
    }
}
