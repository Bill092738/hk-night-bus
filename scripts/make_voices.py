"""Record what is said in the game with Ming-3.0-tts, offline.

  scripts/setup_voices.sh DIR                              once
  DIR/env/bin/python scripts/make_voices.py DIR            the announcements of the free ride, into assets/voice
  DIR/env/bin/python scripts/make_voices.py DIR stories/ID a story, into stories/ID/voice

Only lines without a recording are made; recordings nobody needs any more are removed. Every speaker gets one
invented voice from the description in story.json, kept in voice/cast, and speaks all three languages with it.
Each line is read several times. Two speech recognisers write down what they hear, and the take whose sounds are
closest to the script and whose voice is closest to the speaker's is kept. Lines below the mark are listed: listen to those.
"""
import argparse, hashlib, json, os, random, re, subprocess, sys, tempfile
import numpy as np, torch, torchaudio, soundfile as sf

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ANNOUNCER = "二十多岁的女性，声音清晰明亮，发音标准，语气平稳礼貌，像巴士上的报站广播。"
SAMPLE = "今晚的雨下得很大，街上的人不多。车子开得很慢，窗外的灯一盏一盏地过去。"
RATE = 44100


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("tools"); ap.add_argument("story", nargs="?")
    ap.add_argument("--takes", type=int, default=5); ap.add_argument("--again", default="", help="record files again whose names start with this, or several with commas between")
    a = ap.parse_args()
    tools, story = os.path.abspath(a.tools), os.path.abspath(a.story) if a.story else None
    out = os.path.join(story, "voice") if story else os.path.join(ROOT, "assets/voice")
    cmd = ["dotnet", "run", "--project", "src/NightBus.Tools", "-c", "Release", "--", "voices"] + ([story] if story else [])
    want = json.loads(subprocess.run(cmd, check=True, capture_output=True, text=True, cwd=ROOT).stdout)
    lines = {l["file"]: l for l in want["lines"]}
    for lang in ("yue", "cmn", "en"):
        d = os.path.join(out, lang)
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if f.endswith(".ogg") and (f"{lang}/{f}" not in lines or a.again and f.startswith(tuple(a.again.split(",")))): os.remove(os.path.join(d, f)); print("removed", lang, f)
    todo = [l for f, l in lines.items() if not os.path.exists(os.path.join(out, f))]
    print(f"{len(lines)} lines, {len(todo)} to record")
    if not todo: return
    voices = {"報站": ANNOUNCER, **want["voices"]}
    for who in {l["speaker"] for l in todo}:
        if who not in voices: sys.exit(f"story.json: \"voices\" does not say what {who} sounds like")
    studio = Studio(tools)
    cast = {}
    def home(who): return os.path.join(ROOT, "assets/voice/cast") if who == "報站" else os.path.join(out, "cast")
    # Those who have a voice come first, so that a new one is chosen to sound unlike all of them.
    everybody = [w for w in dict.fromkeys(l["speaker"] for l in lines.values()) if w in voices]
    have = [w for w in everybody if os.path.exists(os.path.join(home(w), sample_name(w, voices[w])))]
    for who in have + [w for w in dict.fromkeys(l["speaker"] for l in todo) if w not in have]: cast[who] = studio.cast(who, voices[who], home(who), list(cast.values()))
    doubtful = []
    for i, l in enumerate(todo):
        best = studio.record(l, cast[l["speaker"]], a.takes)
        write(os.path.join(out, l["file"]), best["audio"])
        flag = "" if best["error"] <= .2 and best["same"] >= .45 else "  LISTEN"
        if flag: doubtful.append(l["file"])
        print(f"{i + 1:3}/{len(todo)} {l['language']} {l['speaker']} {len(best['audio']) / RATE:.1f}s error {best['error']:.2f} voice {best['same']:.2f}{flag}  {l['text']}  [heard {best['heard']}]", flush=True)
    print("listen to:", *doubtful) if doubtful else print("all lines understood")


def sample_name(who, what): return hashlib.sha256(f"{who}\n{what}".encode()).hexdigest()[:12] + ".ogg"


def write(path, x):
    """Even loudness, short silences at the ends, small files."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    loud = np.flatnonzero(np.convolve(np.abs(x), np.ones(441) / 441, "same") > .006)
    x = x[max(0, loud[0] - int(.06 * RATE)): loud[-1] + int(.18 * RATE)].copy()
    n = int(.02 * RATE); x[:n] *= np.linspace(0, 1, n); x[-n:] *= np.linspace(1, 0, n)
    frames = np.lib.stride_tricks.sliding_window_view(np.pad(x, (0, 2048)), 2048)[::1024]
    rms = np.sqrt((frames ** 2).mean(1)); speech = np.sqrt((rms[rms > rms.max() * .1] ** 2).mean())
    x *= min(.11 / speech, .95 / np.abs(x).max())
    with tempfile.TemporaryDirectory() as t:
        sf.write(t + "/a.wav", x, RATE)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", t + "/a.wav", "-ac", "1", "-c:a", "libvorbis", "-q:a", "4", "-bitexact", "-map_metadata", "-1", path], check=True)


class Studio:
    def __init__(self, tools):
        sys.path.insert(0, os.path.join(tools, "src/ming"))
        from ming_tts import MingTTS
        from transformers import WhisperForConditionalGeneration, WhisperProcessor
        from loguru import logger
        import opencc, modeling_bailingmm
        logger.remove()
        for n in ("tqdm", "trange"):            # one progress bar for every sentence is too many
            if callable(getattr(modeling_bailingmm, n, None)): setattr(modeling_bailingmm, n, lambda it, *a, **k: it)
        self.ming = MingTTS(os.path.join(tools, "ming05"), device="cuda:0", text_normalization=False)
        self.ears = {}
        for lang, d in (("cmn", "asr"), ("yue", "asr_yue")):
            p = os.path.join(tools, d)
            self.ears[lang] = (WhisperProcessor.from_pretrained(p), WhisperForConditionalGeneration.from_pretrained(p, torch_dtype=torch.float16).to("cuda"))
        self.simple, self.trad = opencc.OpenCC("t2s"), opencc.OpenCC("s2t")

    def say(self, seed, seconds, **k):
        """Now and then the model does not notice that it has finished; the limit keeps that short."""
        random.seed(seed); np.random.seed(seed); torch.manual_seed(seed); torch.cuda.manual_seed_all(seed)
        return self.ming.synthesize(max_length=60, max_decode_steps=int(seconds * 13), **k)[0].float().cpu().numpy()

    def print_of(self, x):
        e = self.ming.spkemb_extractor(torchaudio.functional.resample(torch.from_numpy(np.ascontiguousarray(x))[None], RATE, 16000))[0].numpy()
        return e / np.linalg.norm(e)

    def hear(self, x, lang):
        p, m = self.ears["yue" if lang == "yue" else "cmn"]
        x = torchaudio.functional.resample(torch.from_numpy(np.ascontiguousarray(x)), RATE, 16000).numpy()
        f = p(x, sampling_rate=16000, return_tensors="pt").input_features.to("cuda", torch.float16)
        with torch.no_grad(): ids = m.generate(f, language="en" if lang == "en" else "zh", task="transcribe", max_new_tokens=120)
        return p.batch_decode(ids, skip_special_tokens=True)[0].strip()

    def sounds(self, s, lang):
        """Text as a list of syllables or letters, so that a wrong character with the right sound is no mistake."""
        if lang == "en": return list(re.sub(r"[^a-z0-9]", "", s.lower()))      # letters: nobody hears whether Ping Lan is one word
        s = re.sub(r"[^\u3400-\u9fff]", "", s)
        if lang == "yue":
            import ToJyutping
            return [j or c for c, j in ToJyutping.get_jyutping_list(self.trad.convert(s))]
        from pypinyin import lazy_pinyin, Style
        return lazy_pinyin(self.simple.convert(s), style=Style.TONE3, neutral_tone_with_five=True)

    def error(self, want, got, lang):
        a, b = self.sounds(want, lang), self.sounds(got, lang)
        def cost(x, y):
            if x == y: return 0
            return .3 if lang != "en" and x.rstrip("0123456789") == y.rstrip("0123456789") else 1       # right syllable, other tone
        return dist(a, b, cost) / max(1, len(a))

    def cast(self, who, what, folder, others):
        """The voice of a speaker: designed once, then a sample of it is the reference for every line."""
        path = os.path.join(folder, sample_name(who, what))
        if not os.path.exists(path):
            best = None
            for seed in range(6):
                x = self.say(seed, 14, task="VOICE_DESIGN", language_id="Chinese", text=SAMPLE, controls={"style": what})
                e, p, f = self.error(SAMPLE, self.hear(x, "cmn"), "cmn"), self.print_of(x), pitch(x)
                alike = max([float(p @ o["print"]) for o in others], default=0)
                wrong = f > 175 if "男" in what else f < 150
                score = e + .5 * max(0, alike - .3) + wrong
                print(f"  {who} try {seed}: {len(x) / RATE:.1f}s error {e:.2f} pitch {f:.0f} Hz, nearest other voice {alike:.2f}", flush=True)
                if best is None or score < best[0]: best = (score, x)
            write(path, best[1])
        x, sr = sf.read(path, dtype="float32")
        wav = os.path.join(tempfile.gettempdir(), "nightbus_" + os.path.basename(path)[:-4] + ".wav"); sf.write(wav, x, sr)
        return {"wav": wav, "print": self.print_of(x)}

    def record(self, l, voice, takes):
        lang, text = l["language"], l["text"]
        length = 2.5 + (len(text.split()) * .6 if lang == "en" else len(re.sub(r"\W", "", text)) * .42)
        # The model reads simplified characters better, and a pause does not begin a sentence.
        spoken = re.sub(r"^[.…]+", "", self.simple.convert(text) if lang != "en" else text)
        ref = dict(prompt_wav_path=voice["wav"], use_spk_emb=True)
        k = dict(task="DIALECT", controls={"dialect": "cantonese"}) if lang == "yue" else dict(task="TTS", language_id="English" if lang == "en" else "Chinese", prompt_text=SAMPLE)
        best = None
        for seed in range(takes * 2):
            x = self.say(seed + 100, length * 1.6, text=spoken, **k, **ref)
            if len(x) < RATE * .4 or np.abs(x).max() < .02: continue
            heard = self.hear(x, lang)
            e, same = self.error(text, heard, lang), float(self.print_of(x) @ voice["print"])
            score = e + .4 * max(0, .7 - same) + max(0, len(x) / RATE / length - 1)
            if best is None or score < best["score"]: best = dict(score=score, audio=x, error=e, same=same, heard=heard)
            if seed + 1 >= takes and best["error"] <= .2: break
        if best is None: sys.exit(f"nothing usable for {text}")
        return best


def dist(a, b, cost):
    d = np.zeros((len(a) + 1, len(b) + 1)); d[:, 0] = range(len(a) + 1); d[0] = range(len(b) + 1)
    for i, x in enumerate(a):
        for j, y in enumerate(b): d[i + 1, j + 1] = min(d[i, j + 1] + 1, d[i + 1, j] + 1, d[i, j] + cost(x, y))
    return float(d[-1, -1])


def pitch(x):
    """Median pitch in hertz, from the autocorrelation of the loud parts."""
    n, r = 2048, []
    for i in range(0, len(x) - n * 2, n):
        w = x[i:i + n * 2] * np.hanning(n * 2)
        if np.sqrt((w ** 2).mean()) < .02: continue
        c = np.fft.irfft(np.abs(np.fft.rfft(w, n * 4)) ** 2)
        k = np.argmax(c[RATE // 400:RATE // 60]) + RATE // 400
        if c[k] > .4 * c[0]: r.append(RATE / k)
    return float(np.median(r)) if r else 0


if __name__ == "__main__": main()
