"""Gera as falas offline com a voz Letícia-F123 e uma equalização suave."""
import io
import math
import os
from pathlib import Path
import sys
import wave

import numpy as np


def soften(samples: np.ndarray, rate: int) -> np.ndarray:
    rumble_rate = -math.expm1(-2 * math.pi * 72 / rate)
    low_rate = -math.expm1(-2 * math.pi * 265 / rate)
    high_rate = -math.expm1(-2 * math.pi * 4800 / rate)
    low_reduction = 1 - 10 ** (-3.5 / 20)
    rumble = low = mellow = 0.0
    output = np.empty_like(samples)
    for index, sample in enumerate(samples):
        rumble += rumble_rate * (float(sample) - rumble)
        speech = float(sample) - rumble
        low += low_rate * (speech - low)
        equalized = speech - low_reduction * low
        mellow += high_rate * (equalized - mellow)
        output[index] = 0.87 * equalized + 0.13 * mellow
    return output


def decode(data: bytes) -> tuple[np.ndarray, int]:
    with wave.open(io.BytesIO(data), "rb") as audio:
        if (audio.getnchannels(), audio.getsampwidth()) != (1, 2):
            raise ValueError("A síntese deve produzir áudio mono de 16 bits.")
        samples = np.frombuffer(audio.readframes(audio.getnframes()), dtype="<i2")
        return samples.astype(np.float32) / 32768, audio.getframerate()


def render(tool_folder: Path, output_folder: Path) -> None:
    assets = Path(__file__).resolve().parent
    output_folder.mkdir(parents=True, exist_ok=True)
    packages = tool_folder / "packages"
    sys.path.insert(0, str(packages))
    from rhvoice_wrapper import TTS

    library = next(packages.rglob("RHVoice.dll"))
    language = next((tool_folder / "language").rglob("language.info")).parent
    voice = next((tool_folder / "voice").rglob("voice.info")).parent
    with os.add_dll_directory(str(library.parent)):
        engine = TTS(lib_path=str(library), data_path=str(tool_folder), config_path=str(tool_folder),
                     resources=[str(language), str(voice)], stream=False, threads=1)
        try:
            profile = next(name for name in engine.voice_profiles if "f123" in name.lower())
            for row in (assets / "roteiro.tsv").read_text(encoding="utf-8-sig").splitlines():
                line_id, _, _, caption, *pronunciation = row.split("\t")
                text = pronunciation[0] if pronunciation else caption
                samples, rate = decode(engine.get(text, voice=profile, format_="wav"))
                processed = soften(samples, rate)
                rms = float(np.sqrt(np.mean(processed**2)))
                peak = float(np.max(np.abs(processed)))
                if not np.isfinite(rms) or rms < 0.001 or not peak:
                    raise ValueError(f"A síntese está vazia para {line_id}.")
                processed *= min(10**(-23/20) / rms, 0.92 / peak)
                fade = min(int(rate * 0.012), len(processed))
                processed[-fade:] *= np.linspace(1, 0, fade, dtype=np.float32)
                with wave.open(str(output_folder / f"{line_id}.wav"), "wb") as audio:
                    audio.setparams((1, 2, rate, 0, "NONE", "not compressed"))
                    audio.writeframes((processed * 32767).astype("<i2").tobytes())
                print(f"Letícia-F123 · {line_id}: {len(processed) / rate:.2f}s", flush=True)
        finally:
            engine.join()


if __name__ == "__main__":
    render(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve())
