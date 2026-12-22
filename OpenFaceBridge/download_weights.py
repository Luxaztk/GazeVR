"""Download only the OpenFace weights used by the Unity gaze bridge."""

from pathlib import Path

from huggingface_hub import hf_hub_download


REPOSITORY = "nutPace/openface_weights"
WEIGHTS = (
    "Alignment_RetinaFace.pth",
    "MTL_backbone.pth",
)


def main() -> None:
    output_dir = Path(__file__).resolve().parent / "weights"
    output_dir.mkdir(parents=True, exist_ok=True)

    for filename in WEIGHTS:
        print(f"Downloading {filename}...")
        path = hf_hub_download(
            repo_id=REPOSITORY,
            filename=filename,
            local_dir=str(output_dir),
        )
        print(f"Ready: {path}")


if __name__ == "__main__":
    main()
