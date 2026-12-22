"""Stream OpenFace 3.0 gaze estimates to Unity over UDP.

The bridge keeps the machine-learning dependencies outside Unity. It sends one
small JSON packet per estimate so the Unity project stays easy to build and
demo. Use --backend mock to verify the network path without model weights.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import socket
import sys
import tempfile
import time
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Optional, Protocol


@dataclass
class GazePacket:
    yaw: float
    pitch: float
    confidence: float
    faceDetected: bool
    timestamp: float


class Estimator(Protocol):
    def estimate(self, frame) -> GazePacket:
        ...


class UdpPublisher:
    def __init__(self, host: str, port: int) -> None:
        self.address = (host, port)
        self.socket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)

    def send(self, packet: GazePacket) -> None:
        payload = json.dumps(asdict(packet), separators=(",", ":")).encode("utf-8")
        self.socket.sendto(payload, self.address)

    def close(self) -> None:
        self.socket.close()


class MockEstimator:
    def __init__(self) -> None:
        self.started_at = time.monotonic()

    def estimate(self, frame) -> GazePacket:
        phase = time.monotonic() - self.started_at
        yaw = 0.26 if 2.0 <= phase % 6.0 <= 4.4 else 0.02 * math.sin(phase * 2.0)
        pitch = 0.04 * math.sin(phase * 0.8)
        return GazePacket(yaw, pitch, 1.0, True, time.time())


class OpenFaceEstimator:
    """Adapter for the public OpenFace 3.0 Python package documented by CMU."""

    def __init__(self, face_model: Path, multitask_model: Path, device: str) -> None:
        try:
            from openface.face_detection import FaceDetector
            from openface.multitask_model import MultitaskPredictor
        except ImportError as error:
            raise RuntimeError(
                "OpenFace package is unavailable. Run: pip install -r requirements.txt"
            ) from error

        self.face_detector = FaceDetector(model_path=str(face_model), device=device)
        self.predictor = MultitaskPredictor(model_path=str(multitask_model), device=device)
        self.temp_dir = tempfile.TemporaryDirectory(prefix="openface-gaze-")
        self.frame_path = Path(self.temp_dir.name) / "frame.jpg"
        self.last_detection = None

    def estimate(self, frame) -> GazePacket:
        import cv2

        self.last_detection = None
        if frame is None or not cv2.imwrite(str(self.frame_path), frame):
            return GazePacket(0.0, 0.0, 0.0, False, time.time())

        cropped_face, detections = self.face_detector.get_face(str(self.frame_path))
        if detections is None or len(detections) == 0:
            return GazePacket(0.0, 0.0, 0.0, False, time.time())

        # Guard against empty crops returned when a face is near the frame border.
        if (
            cropped_face is None
            or getattr(cropped_face, "size", 0) == 0
            or len(getattr(cropped_face, "shape", ())) < 2
            or cropped_face.shape[0] <= 0
            or cropped_face.shape[1] <= 0
        ):
            # Fallback: safely clamp the first detection box to frame bounds.
            det = detections[0]
            if len(det) >= 4:
                h, w = frame.shape[:2]
                x1 = max(0, min(w, int(det[0])))
                y1 = max(0, min(h, int(det[1])))
                x2 = max(0, min(w, int(det[2])))
                y2 = max(0, min(h, int(det[3])))
                if x2 > x1 and y2 > y1:
                    cropped_face = frame[y1:y2, x1:x2]
            if (
                cropped_face is None
                or getattr(cropped_face, "size", 0) == 0
                or cropped_face.shape[0] <= 0
                or cropped_face.shape[1] <= 0
            ):
                return GazePacket(0.0, 0.0, 0.0, False, time.time())

        self.last_detection = detections[0]

        try:
            _, gaze_output, _ = self.predictor.predict(cropped_face)
        except cv2.error:
            return GazePacket(0.0, 0.0, 0.0, False, time.time())
        values = gaze_output.detach().cpu().reshape(-1).tolist()
        if len(values) < 2:
            return GazePacket(0.0, 0.0, 0.0, False, time.time())

        confidence = float(detections[0][4]) if len(detections[0]) > 4 else 1.0
        return GazePacket(float(values[0]), float(values[1]), confidence, True, time.time())


def draw_preview(frame, packet: GazePacket, backend: str, detection=None):
    import cv2

    canvas = frame.copy() if frame is not None else None
    if canvas is None:
        import numpy as np

        canvas = np.zeros((480, 720, 3), dtype=np.uint8)

    height, width = canvas.shape[:2]
    origin = (width // 2, height // 2)
    eye_origins = []
    if detection is not None and len(detection) >= 4:
        x1, y1, x2, y2 = (int(value) for value in detection[:4])
        x1 = max(0, min(width - 1, x1))
        x2 = max(0, min(width - 1, x2))
        y1 = max(0, min(height - 1, y1))
        y2 = max(0, min(height - 1, y2))
        origin = ((x1 + x2) // 2, (y1 + y2) // 2)
        face_width = max(1, x2 - x1)
        face_height = max(1, y2 - y1)
        eye_origins = [
            (int(x1 + face_width * 0.35), int(y1 + face_height * 0.40)),
            (int(x1 + face_width * 0.65), int(y1 + face_height * 0.40)),
        ]

        bracket = max(16, min(face_width, face_height) // 7)
        face_color = (244, 212, 66)
        for start, end in (
            ((x1, y1 + bracket), (x1, y1)),
            ((x1, y1), (x1 + bracket, y1)),
            ((x2 - bracket, y1), (x2, y1)),
            ((x2, y1), (x2, y1 + bracket)),
            ((x1, y2 - bracket), (x1, y2)),
            ((x1, y2), (x1 + bracket, y2)),
            ((x2 - bracket, y2), (x2, y2)),
            ((x2, y2), (x2, y2 - bracket)),
        ):
            cv2.line(canvas, start, end, face_color, 3, cv2.LINE_AA)
        cv2.putText(
            canvas,
            f"FACE  {packet.confidence:.2f}",
            (x1, max(24, y1 - 10)),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.65,
            face_color,
            2,
            cv2.LINE_AA,
        )

    color = (80, 230, 160) if packet.faceDetected else (80, 80, 240)
    vector_scale = max(280.0, width * 0.58)
    origins = eye_origins if eye_origins else [origin]
    for gaze_origin in origins:
        endpoint = (
            int(gaze_origin[0] + packet.yaw * vector_scale),
            int(gaze_origin[1] + packet.pitch * vector_scale),
        )
        cv2.circle(canvas, gaze_origin, 5, color, -1, cv2.LINE_AA)
        cv2.arrowedLine(
            canvas,
            gaze_origin,
            endpoint,
            color,
            3,
            cv2.LINE_AA,
            tipLength=0.20,
        )

    overlay = canvas.copy()
    cv2.rectangle(overlay, (0, 0), (width, 64), (7, 17, 31), -1)
    cv2.addWeighted(overlay, 0.86, canvas, 0.14, 0, canvas)
    cv2.putText(
        canvas,
        f"OPENFACE 3.0   YAW {packet.yaw:+.3f}   PITCH {packet.pitch:+.3f}",
        (24, 40),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.68,
        (244, 244, 244),
        2,
        cv2.LINE_AA,
    )

    status = "TRACKING" if packet.faceDetected else "NO FACE"
    status_color = (80, 230, 160) if packet.faceDetected else (80, 140, 245)
    status_size = cv2.getTextSize(status, cv2.FONT_HERSHEY_SIMPLEX, 0.62, 2)[0]
    status_x = max(24, width - status_size[0] - 24)
    cv2.putText(
        canvas,
        status,
        (status_x, height - 24),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.62,
        status_color,
        2,
        cv2.LINE_AA,
    )
    cv2.putText(
        canvas,
        f"LOCAL  /  {backend.upper()}",
        (24, height - 24),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.58,
        (180, 200, 220),
        2,
        cv2.LINE_AA,
    )
    return canvas


def write_preview_file(file_path: Path, image) -> None:
    import cv2

    file_path.parent.mkdir(parents=True, exist_ok=True)
    temporary_path = file_path.with_name(f"{file_path.stem}.tmp{file_path.suffix}")
    if not cv2.imwrite(
        str(temporary_path),
        image,
        [int(cv2.IMWRITE_JPEG_QUALITY), 86],
    ):
        raise RuntimeError(f"Cannot write preview frame: {temporary_path}")
    os.replace(temporary_path, file_path)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--backend", choices=("openface", "mock"), default="openface")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=5052)
    parser.add_argument("--camera", type=int, default=0)
    parser.add_argument("--device", choices=("cpu", "cuda"), default="cpu")
    parser.add_argument(
        "--face-model",
        type=Path,
        default=Path("OpenFaceBridge/weights/Alignment_RetinaFace.pth"),
    )
    parser.add_argument(
        "--multitask-model",
        type=Path,
        default=Path("OpenFaceBridge/weights/MTL_backbone.pth"),
    )
    parser.add_argument("--fps", type=float, default=12.0)
    parser.add_argument(
        "--preview-file",
        type=Path,
        default=Path("OpenFaceBridge/runtime/latest_frame.jpg"),
        help="Annotated JPEG read by Unity. Written atomically on every estimate.",
    )
    parser.add_argument("--headless", action="store_true")
    parser.add_argument("--duration", type=float, default=0.0, help="Stop after N seconds; 0 runs until Q/Ctrl+C.")
    return parser


def make_estimator(args: argparse.Namespace) -> Estimator:
    if args.backend == "mock":
        return MockEstimator()

    missing_models = [
        str(path)
        for path in (args.face_model, args.multitask_model)
        if not path.is_file()
    ]
    if missing_models:
        raise RuntimeError(
            "Missing OpenFace model weight(s): "
            + ", ".join(missing_models)
            + ". Download Alignment_RetinaFace.pth and MTL_backbone.pth into "
            "OpenFaceBridge/weights, or pass --face-model and --multitask-model."
        )
    return OpenFaceEstimator(args.face_model, args.multitask_model, args.device)


def run(args: argparse.Namespace) -> int:
    import cv2

    estimator = make_estimator(args)
    publisher = UdpPublisher(args.host, args.port)
    capture: Optional[cv2.VideoCapture] = None
    frame_interval = 1.0 / max(1.0, args.fps)
    started_at = time.monotonic()

    if args.backend == "openface":
        capture = cv2.VideoCapture(args.camera)
        if not capture.isOpened():
            raise RuntimeError(f"Cannot open camera index {args.camera}")

    print(f"Streaming {args.backend} gaze to udp://{args.host}:{args.port}")
    try:
        while True:
            loop_started = time.monotonic()
            frame = None
            if capture is not None:
                ok, frame = capture.read()
                if not ok:
                    packet = GazePacket(0.0, 0.0, 0.0, False, time.time())
                else:
                    packet = estimator.estimate(frame)
            else:
                packet = estimator.estimate(None)

            publisher.send(packet)

            detection = getattr(estimator, "last_detection", None)
            preview = draw_preview(frame, packet, args.backend, detection)
            write_preview_file(args.preview_file, preview)

            if not args.headless:
                cv2.imshow("OpenFace gaze bridge", preview)
                if cv2.waitKey(1) & 0xFF in (ord("q"), 27):
                    break

            if args.duration > 0 and time.monotonic() - started_at >= args.duration:
                break

            remaining = frame_interval - (time.monotonic() - loop_started)
            if remaining > 0:
                time.sleep(remaining)
    except KeyboardInterrupt:
        pass
    finally:
        if capture is not None:
            capture.release()
        cv2.destroyAllWindows()
        publisher.close()
    return 0


def main() -> int:
    args = build_parser().parse_args()
    try:
        return run(args)
    except RuntimeError as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
