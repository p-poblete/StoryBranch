"""Genera la narración del juego (R9) con una sola voz neuronal: Kokoro-82M, voz af_heart (Apache 2.0).

Escribe en StoryBranch/Assets/Resources/Narration un .ogg por escena y nivel, y timings.json con el
instante real en que empieza cada palabra. Hay que volver a ejecutarlo si cambia el texto de una escena
(la prueba NarrationMatchesEveryScene avisa).

    python3.12 -m venv .venv && .venv/bin/pip install "kokoro==0.9.4" soundfile
    .venv/bin/python tools/generar_voz.py [E1-01 ...]     # sin argumentos: todas las escenas
"""
import json
import re
import sys
from pathlib import Path

import espeakng_loader
import numpy as np
import soundfile as sf

# En Linux, la biblioteca empaquetada busca sus datos en una ruta fija inexistente: se prefiere la del sistema.
SISTEMA = Path("/usr/lib/x86_64-linux-gnu")
if (SISTEMA / "libespeak-ng.so.1").exists():
    espeakng_loader.get_library_path = lambda: str(SISTEMA / "libespeak-ng.so.1")
    espeakng_loader.get_data_path = lambda: str(SISTEMA / "espeak-ng-data")

from kokoro import KPipeline  # noqa: E402

VOZ = "af_heart"
HZ = 24000
PAUSA_PARRAFO = 0.45
ASSETS = Path(__file__).resolve().parent.parent / "StoryBranch/Assets/Resources"
SALIDA = ASSETS / "Narration"

# Nombres y signos que el modelo lee mal (fonemas de misaki).
FONEMAS = {
    "Elena": "ɛlˈAnə", "Elena's": "ɛlˈAnəz", "Lucía": "lusˈiə", "Lucía's": "lusˈiəz", "Aval": "əvˈɑl",
    "4.0": "fˈɔɹ pYnt ˈO", "6:40": "sˈɪks fˈɔɹTi", "→": "tə",
}


def narrar(pipe, texto):
    """Devuelve (audio, inicio en segundos de cada palabra \\S+ del texto)."""
    audio, marcas, t = [], [], 0.0  # marcas: (posición en el texto, segundo)
    for m in re.finditer(r"[^\n]+", texto):
        parrafo = m.group().replace("’", "'")  # misma longitud: las posiciones no cambian
        _, tokens = pipe.g2p(parrafo)
        for tk in tokens:
            if tk.text in FONEMAS:
                tk.phonemes = FONEMAS[tk.text]
        cursor = 0
        for r in pipe.generate_from_tokens(tokens=tokens, voice=VOZ):
            for tk in r.tokens:
                pos = parrafo.find(tk.text, cursor)
                if pos < 0:
                    raise ValueError(f"No se localiza «{tk.text}» en: {parrafo}")
                cursor = pos + len(tk.text)
                if tk.start_ts is not None and re.search(r"\w|→", tk.text):
                    marcas.append((m.start() + pos, t + tk.start_ts))
            a = r.audio.numpy()
            audio.append(a)
            t += len(a) / HZ
        audio.append(np.zeros(int(PAUSA_PARRAFO * HZ), dtype=np.float32))
        t += int(PAUSA_PARRAFO * HZ) / HZ

    inicios, previo = [], 0.0
    for w in re.finditer(r"\S+", texto):
        previo = next((s for p, s in marcas if w.start() <= p < w.end()), previo)
        inicios.append(round(float(previo), 3))
    onda = np.concatenate(audio)
    voz = onda[np.abs(onda) > 0.01]
    onda = onda * min(0.1 / np.sqrt(np.mean(voz**2)), 0.89 / np.abs(onda).max())  # mismo volumen en todas
    return onda, inicios


def main():
    SALIDA.mkdir(exist_ok=True)
    indice = SALIDA / "timings.json"
    pedidas = set(sys.argv[1:])
    clips = {}
    if pedidas and indice.exists():
        clips = {c["id"]: c for c in json.loads(indice.read_text("utf-8"))["clips"]}
    pipe = KPipeline(lang_code="a", repo_id="hexgrad/Kokoro-82M")
    for archivo in sorted((ASSETS / "Historias").glob("*.json")):
        for nodo in json.loads(archivo.read_text("utf-8"))["nodes"]:
            if pedidas and nodo["id"] not in pedidas:
                continue
            for variante in nodo["texts"]:
                clave = f"{nodo['id']}_{variante['level']}"
                onda, inicios = narrar(pipe, variante["body"])
                sf.write(SALIDA / f"{clave}.ogg", onda, HZ, format="OGG", subtype="VORBIS")
                clips[clave] = {"id": clave, "text": variante["body"], "starts": inicios}
                print(f"{clave}: {len(onda) / HZ:.1f} s, {len(inicios)} palabras", flush=True)
    filas = ",\n".join(json.dumps(clips[k], ensure_ascii=False) for k in sorted(clips))  # una escena por línea
    indice.write_text(f'{{"voice": "{VOZ}", "clips": [\n{filas}\n]}}\n', "utf-8")


if __name__ == "__main__":
    main()
