using UnityEngine;
using UnityEngine.InputSystem;

namespace ParticleCourse.GazeDemo
{
    public sealed class GazeDemoController : MonoBehaviour
    {
        [Header("Scene references")]
        [SerializeField] private UdpGazeReceiver receiver;
        [SerializeField] private GazeDemoView view;

        [Header("Interaction")]
        [Tooltip("OpenFace gaze values are normally radians.")]
        [SerializeField] private float rightThresholdRadians = 0.15f;
        [SerializeField] private float holdSeconds = 1.5f;
        [SerializeField] private float smoothingSpeed = 9f;
        [SerializeField] private float effectLingerSeconds = 1.25f;
        [SerializeField] private bool invertYaw;

        private readonly GazeHoldTrigger holdTrigger = new GazeHoldTrigger();
        private Vector2 filteredGaze;
        private Vector2 calibrationCenter;
        private Vector2 mockGaze;
        private float effectVisibleUntil;

        private void Awake()
        {
            if (receiver == null)
            {
                receiver = GetComponent<UdpGazeReceiver>();
            }

            if (view == null)
            {
                view = GetComponent<GazeDemoView>();
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            bool hasLiveFace = receiver != null && receiver.HasFreshSample &&
                               receiver.LatestPacket.faceDetected;
            Vector2 rawGaze = hasLiveFace
                ? new Vector2(receiver.LatestPacket.yaw, receiver.LatestPacket.pitch)
                : ReadMockGaze(keyboard);

            if (keyboard != null && keyboard.iKey.wasPressedThisFrame)
            {
                invertYaw = !invertYaw;
            }

            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                calibrationCenter = rawGaze;
                holdTrigger.Reset();
            }

            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                calibrationCenter = Vector2.zero;
                filteredGaze = Vector2.zero;
                mockGaze = Vector2.zero;
                holdTrigger.Reset();
            }

            float blend = 1f - Mathf.Exp(-smoothingSpeed * Time.unscaledDeltaTime);
            filteredGaze = Vector2.Lerp(filteredGaze, rawGaze - calibrationCenter, blend);
            float horizontal = (invertYaw ? -1f : 1f) * filteredGaze.x;
            bool triggered = holdTrigger.Update(
                horizontal,
                rightThresholdRadians,
                holdSeconds,
                Time.unscaledDeltaTime);

            if (triggered || holdTrigger.IsTriggered)
            {
                effectVisibleUntil = Time.unscaledTime + effectLingerSeconds;
            }

            bool showEffect = Time.unscaledTime <= effectVisibleUntil;
            string source = hasLiveFace
                ? $"OPENFACE UDP :{receiver.ListenPort}"
                : "MO PHONG - CHUA NHAN OPENFACE";
            float confidence = hasLiveFace ? receiver.LatestPacket.confidence : 1f;
            view.Render(
                filteredGaze,
                horizontal >= rightThresholdRadians,
                holdTrigger.Progress01,
                showEffect,
                source,
                confidence,
                invertYaw);
        }

        private Vector2 ReadMockGaze(Keyboard keyboard)
        {
            Vector2 desired = Vector2.zero;
            if (keyboard != null)
            {
                desired.x = (keyboard.rightArrowKey.isPressed ? 1f : 0f) -
                            (keyboard.leftArrowKey.isPressed ? 1f : 0f);
                desired.y = (keyboard.upArrowKey.isPressed ? 1f : 0f) -
                            (keyboard.downArrowKey.isPressed ? 1f : 0f);
            }

            desired *= 0.28f;
            float blend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            mockGaze = Vector2.Lerp(mockGaze, desired, blend);
            return mockGaze;
        }
    }
}
