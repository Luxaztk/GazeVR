using UnityEngine;

namespace ParticleCourse.GazeDemo
{
    public sealed class GazeHoldTrigger
    {
        public float Progress01 { get; private set; }
        public bool IsTriggered { get; private set; }

        public void Reset()
        {
            Progress01 = 0f;
            IsTriggered = false;
        }

        public bool Update(float horizontalGaze, float rightThreshold, float holdSeconds, float deltaTime)
        {
            if (horizontalGaze < rightThreshold)
            {
                Progress01 = 0f;
                IsTriggered = false;
                return false;
            }

            float safeHoldSeconds = Mathf.Max(0.01f, holdSeconds);
            Progress01 = Mathf.Clamp01(Progress01 + Mathf.Max(0f, deltaTime) / safeHoldSeconds);
            bool triggeredThisFrame = !IsTriggered && Progress01 >= 1f;
            IsTriggered = Progress01 >= 1f;
            return triggeredThisFrame;
        }
    }
}
