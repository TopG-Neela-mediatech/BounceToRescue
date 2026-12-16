"""Writes AudioXL/Bounce To The Rescue - Audio Script.xlsx (Sheet1, same columns + widths as every Playschool game) and the
voice tables of the .md between marker comments. Keys must match AudioMapper in Assets/Scripts/SoundManager.cs.
Run:  python Docs/Tools/make_audio_script.py   (also checks every mapper key has a row and every row a key)"""
import os
import re
import openpyxl
from openpyxl.styles import Alignment, Font

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
NAME = "Bounce To The Rescue"
OUT = os.path.join(ROOT, "AudioXL", NAME + " - Audio Script.xlsx")
MD = os.path.join(ROOT, "AudioXL", NAME + " - Audio Script.md")
A = "bouncetotherescue"

ROWS = [
    "## Opening story (first launch only; 3 slides, pictures story_1-3.png; the captions in the builder's BuildStory() are the same text)",
    ("Oh no! The toy park's rescue machines stopped working!", "Excited", "slide1"),
    ("Our friends are waiting for help. Follow the cable to the big green button!", "Encouraging", "slide2"),
    ("Pull back the ball and let go. Bounce it on the pads to hit the button!", "Encouraging", "slide3"),
    "## Level intros (friend + objective in one line, never a level number; friends: Teddy, puppy, duck, kitten, explorer, hedgehog, fox, Teddy in the train, rabbit, Teddy and puppy)",
    ("Teddy is stuck up high! Pull the ball back and let go. Bounce it on the purple pad to hit the green button!", "Encouraging", "levelintro1"),
    ("The puppy needs a bridge! The pad is up high. Try a new pull to bounce the ball to the button.", "Encouraging", "levelintro2"),
    ("The duck is waiting by the canal! Bounce the ball through the little gap to hit the button.", "Cheerful", "levelintro3"),
    ("The kitten is in the basket! Bounce on the pad, miss the moving wall, and hit the button.", "Excited", "levelintro4"),
    ("The explorer is behind the big gate! Hit button one first, then button two.", "Excited", "levelintro5"),
    ("The hedgehog is far away! Bounce over the wall and under the roof to reach the button.", "Informative", "levelintro6"),
    ("The fox needs help! Bounce on the moving pad and over the tall wall to the button.", "Excited", "levelintro7"),
    ("Teddy's train is stuck! Hit the blue panel at the top first, then the button.", "Informative", "levelintro8"),
    ("The rabbit is waiting! Only one pad, and the button is moving. Watch it, then let go!", "Excited", "levelintro9"),
    ("Teddy and the puppy are waiting! Hit button one, then button two, to open the big gate!", "Excited", "levelintro10"),
    "## First bounce (level 1 only: the ball lands on a pad for the first time)",
    ("Boing! Great bounce!", "Excited", "firstbounce"),
    "## Ball bounces on a pad - one picked at random, throttled (1st bounce, then every 3rd, never within 7 s)",
    ("Boing, boing! Nice bounce!", "Cheerful", "bounce1"),
    ("Wheee! Up it goes!", "Excited", "bounce2"),
    ("Great shot! Keep going!", "Encouraging", "bounce3"),
    "## Ball missed (it fell down or flew away; a new ball comes back) - one picked at random, throttled (every 2nd miss, never within 8 s)",
    ("Oops! Try again, you can do it!", "Encouraging", "miss1"),
    ("So close! Pull back a little and let go again.", "Encouraging", "miss2"),
    ("Oh, the ball fell down. Let's try another bounce!", "Encouraging", "miss3"),
    ("That's okay! Try a different pull.", "Encouraging", "miss4"),
    "## Button one done (the two-button levels only; the second pad rises) - one picked at random",
    ("Button one is done! Watch the pad rise!", "Excited", "stagedone1"),
    ("Click! The first button is on. Now the next one!", "Cheerful", "stagedone2"),
    "## Level won (as the rescue starts) - one picked at random",
    ("Yay! You rescued our friend!", "Excited", "levelwin1"),
    ("Hooray! The machine is working again!", "Excited", "levelwin2"),
    ("Woo-hoo! Super bounce, super rescue!", "Excited", "levelwin3"),
    ("Yay! Our friend is safe and happy!", "Cheerful", "levelwin4"),
    "## Level lost (all 3 lives gone, retry pop-up) - one picked at random",
    ("Oh no, no more tries! Let's rescue our friend again!", "Encouraging", "levellose1"),
    ("That's okay! Let's try again, our friend is waiting for you!", "Encouraging", "levellose2"),
    ("Uh-oh! Don't worry. Let's give it one more go!", "Encouraging", "levellose3"),
    "## Idle (no touch for about 10 s; plays with the hand hint) - one picked at random, at most every 15 s",
    ("Pull the ball back, then let go!", "Encouraging", "idle1"),
    ("Let's play! Pull back the ball and bounce it to the button!", "Cheerful", "idle2"),
    "## Help shot (3 misses in a row: the hand shows the way) - one picked at random, at most every 12 s",
    ("Watch me! Pull back and let go.", "Informative", "helpshot1"),
    ("Here's a hint! Pull the ball back like this, then let go.", "Informative", "helpshot2"),
    "## Ending story (after the last rescue; the slide caption in the builder's BuildOutro() is the same text)",
    ("Hooray! Teddy, the puppy and all our friends are rescued! You are a Bounce Rescue Hero!", "Excited", "outro1"),
]

entries = [r for r in ROWS if isinstance(r, tuple)]
keys = [k for _, _, k in entries]
assert len(keys) == len(set(keys)), "duplicate keys"

# --- sheet ---
wb = openpyxl.Workbook()
ws = wb.active
ws.title = "Sheet1"
ws.append(["voiceover_text", "emotion", "activity_name", "voiceover_title"])
for text, emotion, key in entries:
    assert emotion in ("Excited", "Cheerful", "Encouraging", "Informative"), emotion
    assert not re.search(r"\blevel \d", text, re.I), "no level numbers: " + text
    ws.append([text, emotion, A, key])
for col, w in zip("ABCD", (90, 16, 18, 20)):
    ws.column_dimensions[col].width = w
for row in ws.iter_rows():
    for c in row:
        c.font = Font(name="Arial", size=10, bold=c.row == 1)
        c.alignment = Alignment(vertical="top", wrap_text=c.column == 1 and c.row > 1)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
wb.save(OUT)
print(f"{len(entries)} rows -> {OUT}")

# --- mapper check: every key in SoundManager.AudioMapper has a row and every row a key ---
src = open(os.path.join(ROOT, "Assets", "Scripts", "SoundManager.cs"), encoding="utf-8").read()
mapper = src[src.index("class AudioMapper"):]
mapper_keys = set()
for m in re.finditer(r"public string(?:\[\])? \w+ = (\{[^}]*\}|\"[^\"]*\")", mapper):
    mapper_keys.update(re.findall(r"\"([^\"]+)\"", m.group(1)))
rows = set(keys)
missing_rows, missing_keys = sorted(mapper_keys - rows), sorted(rows - mapper_keys)
assert not missing_rows, "mapper keys without a row: %s" % missing_rows
assert not missing_keys, "rows without a mapper key: %s" % missing_keys
print(f"mapper check OK: {len(mapper_keys)} keys == {len(rows)} rows")

# --- md: voice tables between the markers ---
BEGIN, END = "<!-- voice-script:begin -->", "<!-- voice-script:end -->"
parts = [BEGIN, "", "## 2. Voice-over script", "",
         "Voice direction: a warm, cheerful big-sister / big-brother narrator for ages 3-6. Smiling, clear and slow, short lines. "
         "Never scolding: misses are always encouraging. No line says a level number.", ""]
for r in ROWS:
    if isinstance(r, str):
        parts += ["", "### " + r[3:], "", "| Key | Line | Emotion |", "|---|---|---|"]
    else:
        text, emotion, key = r
        parts.append(f"| `{key}` | \"{text}\" | {emotion} |")
parts += ["", END]
block = "\n".join(parts)
md = open(MD, encoding="utf-8").read()
md = md[:md.index(BEGIN)] + block + md[md.index(END) + len(END):]
clip_block = "```\n" + "\n".join(keys) + "\n```"
md = re.sub(r"(<!-- clips:begin -->\n).*?(\n<!-- clips:end -->)", lambda m: m.group(1) + clip_block + m.group(2), md, flags=re.S)
md = md.replace("{{COUNT}}", str(len(keys)))
open(MD, "w", encoding="utf-8").write(md)
print("md tables ->", MD)
