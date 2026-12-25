"""Slices the supplied multi-state button sheets into individual single-sprite PNGs.

Why: the Unity project keeps sprite import dead simple (one texture = one sprite, no
sprite-sheet metadata to maintain by hand), and every button state can be referenced by
name from the scene builder.

Sources (Assets/UI/Sprites/Provided/):
  * slot_machine_buttons-02.png (X / close,   256x1024 = 4 states, top to bottom)
  * slot_machine_buttons-03.png (right arrow, 256x1024 = 4 states)
  * slot_machine_buttons-04.png (left arrow,  256x1024 = 4 states)
  * Yes_No_Btn.png              (990x690 = 3 rows x 2 columns: YES | NO, states normal/hover/pressed)

Outputs (Assets/UI/Sprites/Generated/):
  btn_close_<state>.png, btn_right_<state>.png, btn_left_<state>.png (4 states each)
  yes_<state>.png, no_<state>.png (3 states each)

Run from the project root:  python Tools/slice_provided_buttons.py
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
PROVIDED = ROOT / "Assets" / "UI" / "Sprites" / "Provided"
OUT = ROOT / "Assets" / "UI" / "Sprites" / "Generated"

ICON_STATES = ["normal", "highlighted", "pressed", "disabled"]
ICON_SOURCES = {
    "btn_close": "slot_machine_buttons-02.png",
    "btn_right": "slot_machine_buttons-03.png",
    "btn_left": "slot_machine_buttons-04.png",
}
CONFIRM_STATES = ["normal", "highlighted", "pressed"]


def alpha_bbox(image: Image.Image, threshold: int = 10):
    alpha = image.getchannel("A")
    mask = alpha.point(lambda v: 255 if v > threshold else 0)
    return mask.getbbox()


def slice_icons() -> None:
    for prefix, filename in ICON_SOURCES.items():
        sheet = Image.open(PROVIDED / filename).convert("RGBA")
        assert sheet.size == (256, 1024), f"{filename}: unexpected size {sheet.size}"
        cells = [sheet.crop((0, row * 256, 256, (row + 1) * 256)) for row in range(4)]

        # One shared crop rectangle for every state keeps the icon perfectly aligned when
        # the Button swaps sprites on hover / press / disable.
        bboxes = [alpha_bbox(cell) for cell in cells if alpha_bbox(cell) is not None]
        x0 = max(0, min(b[0] for b in bboxes) - 8)
        y0 = max(0, min(b[1] for b in bboxes) - 8)
        x1 = min(256, max(b[2] for b in bboxes) + 8)
        y1 = min(256, max(b[3] for b in bboxes) + 8)

        for state, cell in zip(ICON_STATES, cells):
            out = cell.crop((x0, y0, x1, y1))
            out.save(OUT / f"{prefix}_{state}.png")
            print(f"{prefix}_{state}.png {out.size}")


def slice_confirm() -> None:
    sheet = Image.open(PROVIDED / "Yes_No_Btn.png").convert("RGBA")
    assert sheet.size == (990, 690), f"Yes_No_Btn.png: unexpected size {sheet.size}"

    # 2 columns (YES, NO) x 3 rows (normal top, highlighted middle, pressed bottom) of 495x230.
    for column, label in enumerate(["yes", "no"]):
        cell_x = column * 495
        cells = [
            sheet.crop((cell_x, row * 230, cell_x + 495, (row + 1) * 230))
            for row in range(3)
        ]
        bboxes = [alpha_bbox(cell) for cell in cells if alpha_bbox(cell) is not None]
        x0 = max(0, min(b[0] for b in bboxes) - 10)
        y0 = max(0, min(b[1] for b in bboxes) - 10)
        x1 = min(495, max(b[2] for b in bboxes) + 10)
        y1 = min(230, max(b[3] for b in bboxes) + 10)
        for state, cell in zip(CONFIRM_STATES, cells):
            out = cell.crop((x0, y0, x1, y1))
            out.save(OUT / f"{label}_{state}.png")
            print(f"{label}_{state}.png {out.size}")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    slice_icons()
    slice_confirm()
    print("Done.")
