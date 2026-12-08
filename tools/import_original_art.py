"""Import the source portrait assets from local STS1 JARs."""

from argparse import ArgumentParser
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile

from PIL import Image, ImageOps

POWER_PORTRAITS = {
    "CharmingRhythm", "CommonPower", "ExhaustPower", "Nameless", "NegativeOptimization",
    "Pendulum", "Stacked", "StrangeTrigger", "TemporaryPower", "ThereIsNoForm",
    "Unstackable", "YuGiOh",
}


def import_art(jar: Path, output: Path) -> None:
    source_root = "AwfulAuthorResources/img/"
    with ZipFile(jar) as source:
        # The original power cards share one silhouette at each resolution.
        power_masks = {}
        for suffix in ("", "_p"):
            with Image.open(BytesIO(source.read(f"{source_root}cards/Stacked{suffix}.png"))) as reference:
                power_masks[reference.size] = reference.getchannel("A").tobytes()
        with Image.open(BytesIO(source.read(source_root + "1024/bg_power.png"))) as frame:
            power_fill = frame.getpixel((512, 750))

        track = output.parent / "audio" / "Haruhikage.mp3"
        track.parent.mkdir(parents=True, exist_ok=True)
        track.write_bytes(source.read("AwfulAuthorResources/audio/Haruhikage.mp3"))

        for entry in source.namelist():
            if not entry.startswith(source_root) or not entry.endswith(".png"):
                continue
            relative = entry[len(source_root):]
            if relative.startswith(("cards/", "powers/", "relics/", "icons/")):
                destination = output / relative
                destination.parent.mkdir(parents=True, exist_ok=True)
                data = source.read(entry)
                if relative.startswith("cards/") and destination.stem.removesuffix("_p") in POWER_PORTRAITS:
                    with Image.open(BytesIO(data)).convert("RGBA") as portrait:
                        if portrait.getchannel("A").tobytes() == power_masks.get(portrait.size):
                            paper = Image.new("RGBA", portrait.size, power_fill)
                            Image.alpha_composite(paper, portrait).save(destination)
                            continue
                        print(f"Review original transparency before filling {relative}")
                destination.write_bytes(data)

        frames = output / "frames"
        frames.mkdir(parents=True, exist_ok=True)
        for card_type in ("attack", "skill", "power"):
            with Image.open(BytesIO(source.read(f"{source_root}1024/bg_{card_type}.png"))) as image:
                image.crop(image.getchannel("A").getbbox()).save(frames / f"{card_type}.png")

        character = output / "character"
        character.mkdir(parents=True, exist_ok=True)
        for original, name, trim in (
            ("char/character.png", "combat", True),
            ("char/corpse.png", "corpse", True),
            ("char/shoulder1.png", "rest", True),
            ("char/shoulder2.png", "sleep", True),
            ("UI/charSelect/SelectPortrait.png", "selection", False),
            ("UI/charSelect/SelectButton.png", "icon", True),
            ("char/card_orb.png", "energy", True),
            ("char/small_orb.png", "energy_text", False),
        ):
            encoded = source.read(source_root + original)
            destination = character / f"{name}.png"
            if trim:
                with Image.open(BytesIO(encoded)) as image:
                    image.crop(image.getbbox()).save(destination)
            else:
                destination.write_bytes(encoded)


def import_base_game_portraits(jar: Path, output: Path) -> None:
    cards = output / "cards"
    cards.mkdir(parents=True, exist_ok=True)
    with ZipFile(jar) as source:
        atlas = source.read("cards/cards.atlas").decode().splitlines()
        for region_name, model in (
            ("red/attack/heavy_blade", "OriginalHeavyBlade"),
            ("blue/skill/recycle", "OriginalRecycle"),
        ):
            region, fields = read_atlas_region(source, "cards", atlas, region_name)
            width, height = map(int, fields["orig"].split(", "))
            left, bottom = map(int, fields["offset"].split(", "))
            portrait = Image.new("RGBA", (width, height))
            # Atlas coordinates start at the top left, but trim offsets are measured from the bottom.
            portrait.paste(region, (left, height - bottom - region.height))
            portrait.save(cards / f"{model}.png")
            (cards / f"{model}_p.png").write_bytes(source.read(f"images/1024Portraits/{region_name}.png"))


def read_atlas_region(source: ZipFile, folder: str, atlas: list[str], name: str) -> tuple[Image.Image, dict[str, str]]:
    index = atlas.index(name)
    page = next(line for line in reversed(atlas[:index]) if line.endswith(".png"))
    fields = {}
    for line in atlas[index + 1:]:
        if not line.startswith(" "):
            break
        key, value = line.strip().split(": ", 1)
        fields[key] = value
    if fields["rotate"] != "false":
        raise ValueError(f"Unexpected rotated STS1 atlas region: {name}")
    x, y = map(int, fields["xy"].split(", "))
    w, h = map(int, fields["size"].split(", "))
    with Image.open(BytesIO(source.read(f"{folder}/{page}"))) as sheet:
        return sheet.crop((x, y, x + w, y + h)).convert("RGBA"), fields


def import_base_game_effects(jar: Path, output: Path) -> None:
    effects = output / "effects"
    audio = output.parent / "audio" / "effects"
    effects.mkdir(parents=True, exist_ok=True)
    audio.mkdir(parents=True, exist_ok=True)
    with ZipFile(jar) as source:
        atlas = source.read("vfx/vfx.atlas").decode().splitlines()
        for name in (
            "attack/slash_light", "attack/slash_vertical", "attack/slash_horizontal",
            "attack/slash_heavy", "attack/blunt_heavy", "attack/fire",
            "combat/verticalImpact", "combat/weightyImpact", "combat/cleave", "combat/blurDot2",
            "combat/tinyStar2", "combat/strikeLine3", "glowSpark2", "borderGlow2",
        ):
            image, _ = read_atlas_region(source, "vfx", atlas, name)
            image.save(effects / (name.rsplit("/", 1)[-1] + ".png"))
        for name, original in (
            ("fast_slash", "SOTE_SFX_FastAtk_v2"),
            ("heavy_slash", "SOTE_SFX_HeavyAtk_v2"),
            ("heavy_blunt", "SOTE_SFX_HeavyBlunt_v2"),
            ("fire", "SOTE_SFX_FireIgnite_2_v1"),
            ("weighty_impact", "SOTE_SFX_IronClad_Atk_RR2_v2"),
            ("iron_wave", "STS_SFX_DaggerThrow_2_3"),
        ):
            (audio / f"{name}.ogg").write_bytes(source.read(f"audio/sound/{original}.ogg"))


def import_base_game_power_icons(jar: Path, output: Path) -> None:
    powers = output / "powers"
    powers.mkdir(parents=True, exist_ok=True)
    # Calm and Divinity are stances in STS1. Use the Like Water icon and the final eye particle frame.
    regions = {
        "Calm": "like_water",
        "Mantra": "mantra",
        "WheelBattleHymn": "hymn",
        "WheelBerserk": "berserk",
        "WheelBlockReturn": "talk_to_hand",
        "WheelCollect": "energized_blue",
        "WheelDeva": "deva2",
        "WheelDevotion": "devotion",
        "WheelEvolve": "evolve",
        "WheelHeatsink": "heatsink",
        "WheelMagnetism": "magnet",
        "WheelOmega": "omega",
        "WheelRepair": "repair",
        "WheelRetain": "retain",
        "WheelSadistic": "sadistic",
        "WheelStudy": "draw",
    }
    with ZipFile(jar) as source:
        atlas = source.read("powers/powers.atlas").decode().splitlines()
        vfx_atlas = source.read("vfx/vfx.atlas").decode().splitlines()
        eye, _ = read_atlas_region(source, "vfx", vfx_atlas, "combat/stance/eye6")
        for native_size, size in ((48, 32), (128, 84)):
            for name, region in regions.items():
                icon, _ = read_atlas_region(source, "powers", atlas, f"{native_size}/{region}")
                ImageOps.pad(icon, (size, size), Image.Resampling.LANCZOS).save(powers / f"{name}{size}.png")
            ImageOps.pad(eye, (size, size), Image.Resampling.LANCZOS).save(powers / f"Divinity{size}.png")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("jar", type=Path)
    parser.add_argument("--base-game-jar", type=Path, help="STS1 desktop-1.0.jar for replacement portraits, combat effects and power icons")
    args = parser.parse_args()
    assets = Path(__file__).resolve().parents[1] / "assets" / "AwfulAuthor2" / "art"
    import_art(args.jar, assets)
    if args.base_game_jar:
        import_base_game_portraits(args.base_game_jar, assets)
        import_base_game_effects(args.base_game_jar, assets)
        import_base_game_power_icons(args.base_game_jar, assets)
