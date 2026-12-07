"""
Maakt de voice-overs voor de keuken, de tijdsprong en de zwarte kamer.

Leest de regels rechtstreeks uit de C#-bronnen (DialogueManager, KitchenTimelapse, TimelineDirector,
ColonTransition, ColonCellMoment) en schrijft per regel  Assets/Resources/Voices/Dlg_xxxxxxxx.mp3,
met xxxxxxxx = eerste 8 tekens van MD5("Spreker|tekst")  (zelfde sleutel als VoiceLibrary.cs).
"Jij"-regels krijgen bewust geen stem (dat zijn de woorden van de speler).
Van de darm-scènes doet het alleen de verteller in het poliep-moment (ColonCellMoment): de Narrate("...")-zinnen,
de uitleg bij de kijkpunten (regeleinden worden spaties, net als ColonCellMoment.Spoken) en de extra uitleg
in DefaultExtras.

Gebruik (vanuit de map Project/Oncologie):
    python -m pip install --user edge-tts
    python Tools/generate_voices.py            # enkel ontbrekende regels
    python Tools/generate_voices.py --force    # alles opnieuw

Stemmen: Microsoft Edge online neural voices (Vlaams). De tekst gaat naar die online dienst.
"""
import asyncio
import csv
import hashlib
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Voices")

VOICES = {
    # spreker: (stem, tempo, toonhoogte)
    "Luc": ("nl-BE-ArnaudNeural", "-6%", "-6Hz"),       # Luc, 57: iets trager en lager
    "Verteller": ("nl-BE-DenaNeural", "-5%", "+0Hz"),   # rustige vertelster
}

STR = r'"((?:[^"\\]|\\.)*)"'
SOURCES = [
    # (bestand, regex, spreker of None = uit de functienaam)
    ("Assets/Scripts/Dialogue/DialogueManager.cs", r'\b(Luc|Narrator|Me)\(' + STR, None),
    ("Assets/Scripts/IRL/KitchenTimelapse.cs", r'\bSay\(' + STR, "Verteller"),
    ("Assets/Scripts/Timeline/TimelineDirector.cs", r'\bSay\(' + STR, "Verteller"),
    ("Assets/Scripts/IRL/ColonTransition.cs", r'public string line\d\s*=\s*' + STR, "Verteller"),
    ("Assets/Scripts/Immersion/ColonCellMoment.cs", r'\bNarrate\(' + STR, "Verteller"),
]
# Uitleg bij de kijkpunten van het poliep-moment: alle teksten in de 'explanations = new[] { ... }'-blokken
CELL_MOMENT = "Assets/Scripts/Immersion/ColonCellMoment.cs"
FUNC_SPEAKER = {"Luc": "Luc", "Narrator": "Verteller", "Me": "Jij"}


def unescape(s):
    return s.replace('\\"', '"').replace("\\n", "\n").replace("\\\\", "\\")


def key(speaker, text):
    return "Dlg_" + hashlib.md5((speaker + "|" + text.strip()).encode("utf-8")).hexdigest()[:8]


def collect():
    lines, seen = [], set()
    for rel, pattern, fixed in SOURCES:
        src = open(os.path.join(ROOT, rel), encoding="utf-8").read()
        for m in re.finditer(pattern, src):
            if fixed:
                speaker, text = fixed, unescape(m.group(1))
            else:
                speaker, text = FUNC_SPEAKER[m.group(1)], unescape(m.group(2))
            if speaker not in VOICES or not text.strip():
                continue
            k = key(speaker, text)
            if k in seen:
                continue
            seen.add(k)
            lines.append((k, speaker, text, rel))

    src = open(os.path.join(ROOT, CELL_MOMENT), encoding="utf-8").read()
    blocks = list(re.finditer(r'explanations\s*=\s*new\[\]\s*\{(.*?)\}', src, re.S))
    # extra uitleg die alleen de verteller geeft (DefaultExtras)
    blocks += list(re.finditer(r'DefaultExtras\s*=\s*\{(.*?)\};', src, re.S))
    for block in blocks:
        for m in re.finditer(STR, block.group(1)):
            text = unescape(m.group(1)).replace("\n", " ").strip()
            k = key("Verteller", text)
            if text and k not in seen:
                seen.add(k)
                lines.append((k, "Verteller", text, CELL_MOMENT))
    return lines


async def synth(k, speaker, text, force):
    import edge_tts
    path = os.path.join(OUT, k + ".mp3")
    if os.path.exists(path) and not force:
        return False
    voice, rate, pitch = VOICES[speaker]
    await edge_tts.Communicate(text, voice, rate=rate, pitch=pitch).save(path)
    return True


async def main():
    force = "--force" in sys.argv
    os.makedirs(OUT, exist_ok=True)
    lines = collect()
    made = 0
    for k, speaker, text, rel in lines:
        if await synth(k, speaker, text, force):
            made += 1
            print(f"  + {k}  {speaker}: {text[:70]}")
    # overzicht voor het team
    with open(os.path.join(OUT, "voices.csv"), "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["bestand", "spreker", "tekst", "bron"])
        for k, speaker, text, rel in lines:
            w.writerow([k + ".mp3", speaker, text, rel])
    # verouderde bestanden (zin veranderd) melden
    wanted = {k + ".mp3" for k, *_ in lines}
    stale = [f for f in os.listdir(OUT) if f.startswith("Dlg_") and f.endswith(".mp3") and f not in wanted]
    print(f"{len(lines)} regels, {made} nieuw gemaakt. Overzicht: Assets/Resources/Voices/voices.csv")
    if stale:
        print("Niet meer gebruikt (zin gewijzigd, mag weg):", ", ".join(stale))


if __name__ == "__main__":
    asyncio.run(main())
