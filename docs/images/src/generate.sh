#!/bin/sh
# README の図（SVG）を生成する。リポジトリのルートで実行する: sh docs/images/src/generate.sh
set -e
cd "$(dirname "$0")"
python3 file_structure.py ../file-structure.svg
python3 class_diagram.py ../class-diagram.svg
python3 flow.py ../flow.svg
