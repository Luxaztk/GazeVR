using System;

namespace ParticleCourse.GazeDemo
{
    [Serializable]
    public sealed class GazePacket
    {
        public float yaw;
        public float pitch;
        public float confidence;
        public bool faceDetected;
        public double timestamp;
    }
}
