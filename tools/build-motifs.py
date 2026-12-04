"""Builds the label motifs (gift, Christmas tree, pumpkin …) from Microsoft's Fluent Emoji, High Contrast style.

The motifs are one-colour drawings made for high-contrast displays, which is just what a thermal printer
prints well. They are rendered once to PNG and embedded in the app, so the app needs no SVG renderer.

    Source:  https://github.com/microsoft/fluentui-emoji (MIT licence, © Microsoft Corporation)
    Needs:   Python 3 with resvg-py (pip install resvg-py) and internet access to GitHub
    Usage:   python tools/build-motifs.py
          -> writes src/LabelPrinter/Resources/Motifs/<key>.png (256 × 256, black on white)
             and LICENSE-FluentEmoji.txt next to them.

To add a motif: add a line to MOTIFS (key, the emoji's folder name in the repository's assets folder),
run the script, and add the key to Motifs.cs with its names in Strings.resx / Strings.nb.resx.
"""
import io
import os
import sys
import urllib.parse
import urllib.request

import resvg_py

REPO = "https://raw.githubusercontent.com/microsoft/fluentui-emoji/main/"
OUT = os.path.join(os.path.dirname(__file__), "..", "src", "LabelPrinter", "Resources", "Motifs")
SIZE = 256

# (key used in the app, the emoji's folder under assets/). Grouped by occasion; the order is the picker's.
# Left out after a look: "Confetti ball" (reads as jellyfish when small) and "Sun" (a plain ring in this style).
MOTIFS = [
    # Christmas and winter
    ("tree", "Christmas tree"), ("gift", "Wrapped gift"), ("star", "Star"), ("snowflake", "Snowflake"),
    ("bell", "Bell"), ("candle", "Candle"), ("cookie", "Cookie"), ("snowman", "Snowman"),
    # New year
    ("fireworks", "Fireworks"), ("sparkles", "Sparkles"),
    # Easter and spring
    ("rabbit", "Rabbit face"), ("egg", "Egg"), ("chick", "Hatching chick"), ("tulip", "Tulip"),
    # National day and celebrations
    ("flag", "Triangular flag"), ("ribbon", "Ribbon"), ("graduation", "Graduation cap"),
    # Halloween
    ("pumpkin", "Jack-o-lantern"), ("ghost", "Ghost"), ("bat", "Bat"), ("candy", "Candy"), ("web", "Spider web"),
    # Birthdays and parties
    ("cake", "Birthday cake"), ("balloon", "Balloon"), ("party", "Party popper"),
    ("teddy", "Teddy bear"),
    # Love, weddings, christenings and confirmations
    ("heart", "Red heart"), ("ring", "Ring"), ("bouquet", "Bouquet"), ("dove", "Dove"), ("church", "Church"),
    # Thanksgiving
    ("turkey", "Turkey"),
]


def fetch(path: str) -> bytes:
    url = REPO + urllib.parse.quote(path)
    request = urllib.request.Request(url, headers={"User-Agent": "label-motif-builder"})
    with urllib.request.urlopen(request, timeout=30) as response:
        return response.read()


def svg_path(folder: str) -> str:
    """assets/Wrapped gift/High Contrast/wrapped_gift_high_contrast.svg"""
    # Spaces become underscores; hyphens stay (jack-o-lantern_high_contrast.svg).
    file = folder.lower().replace(" ", "_") + "_high_contrast.svg"
    return f"assets/{folder}/High Contrast/{file}"


def main() -> None:
    os.makedirs(OUT, exist_ok=True)
    for key, folder in MOTIFS:
        try:
            svg = fetch(svg_path(folder)).decode("utf-8")
        except Exception as error:  # a renamed emoji: say which, and stop
            sys.exit(f"{key}: could not fetch '{folder}': {error}")
        # Black lines on white: the label's own colours (the renderer turns it into printer dots).
        png = resvg_py.svg_to_bytes(svg_string=svg, width=SIZE, height=SIZE, background="white")
        with open(os.path.join(OUT, key + ".png"), "wb") as f:
            f.write(bytes(png))
        print(f"{key:12} {folder}")
    with open(os.path.join(OUT, "LICENSE-FluentEmoji.txt"), "wb") as f:
        f.write(b"Label motifs: Fluent Emoji (High Contrast) by Microsoft Corporation\n"
                b"https://github.com/microsoft/fluentui-emoji\n\n" + fetch("LICENSE"))
    print(len(MOTIFS), "motifs written to", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
