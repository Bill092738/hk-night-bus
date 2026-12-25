#!/bin/bash
# Set up what scripts/make_voices.py needs: Ming-3.0-tts-0.5B (MIT) and two speech recognisers to check it with.
# About 12 GB on disk, and an NVIDIA card with 6 GB free. Needed only to change what is said. Needs git, curl and uv.
# usage: scripts/setup_voices.sh <dir>, then see scripts/make_voices.py
set -eu
mkdir -p "$1"; cd "$1"; mkdir -p src ming05 asr asr_yue
[ -d src/ming ] || git clone -q https://github.com/inclusionAI/Ming-3.0-tts.git src/ming
git -C src/ming checkout -q c88c023ea6ccc08fd1e7a1d289cb6246c21deff1
[ -x env/bin/python ] || uv venv -q --python 3.10 env
{ grep -vE '^#|^$' src/ming/requirements.txt; printf 'opencc-python-reimplemented\nToJyutping\npypinyin\nscipy\n'; } > req.txt
uv pip install -q --python env/bin/python -r req.txt
get() { local d=$1 r=$2 f; shift 2; for f in "$@"; do [ -s "$d/$f" ] || curl -sfL --retry 3 -A curl -o "$d/$f" "https://huggingface.co/$r/resolve/main/$f"; done; }
get ming05 inclusionAI/Ming-3.0-tts-0.5B config.json configuration.json campplus.onnx merges.txt special_tokens_map.json tokenizer.json tokenizer_config.json vocab.json added_tokens.json model.safetensors
common="config.json generation_config.json preprocessor_config.json tokenizer_config.json vocab.json merges.txt normalizer.json added_tokens.json special_tokens_map.json model.safetensors"
get asr openai/whisper-large-v3-turbo tokenizer.json $common
get asr_yue alvanlii/whisper-small-cantonese $common
echo "ready: $PWD"
