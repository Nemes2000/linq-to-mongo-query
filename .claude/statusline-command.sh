#!/bin/bash
input=$(cat)

MODEL=$(echo "$input" | jq -r '.model.display_name')
DIR=$(echo "$input" | jq -r '.workspace.current_dir')
PCT=$(echo "$input" | jq -r '.context_window.used_percentage // 0' | cut -d. -f1)
COST=$(echo "$input" | jq -r '.cost.total_cost_usd // 0')
DURATION_MS=$(echo "$input" | jq -r '.cost.total_duration_ms // 0')
TOKENS_IN=$(echo "$input" | jq -r '.context_window.total_input_tokens // 0')
TOKENS_OUT=$(echo "$input" | jq -r '.context_window.total_output_tokens // 0')

CYAN='\033[36m'; BOLD='\033[1m'
GREEN='\033[32m'; YELLOW='\033[33m'; RED='\033[31m'; DIM='\033[2m'; RESET='\033[0m'

# Bar color: green <70%, yellow 70-89%, red >=90%
if [ "$PCT" -ge 90 ]; then BAR_COLOR="$RED"
elif [ "$PCT" -ge 70 ]; then BAR_COLOR="$YELLOW"
else BAR_COLOR="$GREEN"; fi

FILLED=$((PCT * 20 / 100)); EMPTY=$((20 - FILLED))
BAR=""; i=0
while [ $i -lt $FILLED ]; do BAR="${BAR}█"; i=$((i+1)); done
while [ $i -lt 20 ];      do BAR="${BAR}░"; i=$((i+1)); done

MINS=$((DURATION_MS / 60000)); SECS=$(((DURATION_MS % 60000) / 1000))
COST_FMT=$(LC_ALL=C printf '$%.4f' "$COST")
TOTAL_TOKENS=$((TOKENS_IN + TOKENS_OUT))

# Git branch (optional)
BRANCH=""
git -C "$DIR" rev-parse --git-dir > /dev/null 2>&1 \
  && BRANCH=" | 🌿 $(git -C "$DIR" branch --show-current 2>/dev/null)"

# Line 1: model, dir, git branch
echo -e "${CYAN}${BOLD}${MODEL}${RESET}  📁 ${DIR##*/}${BRANCH}"

# Line 2: context bar, cost, duration, tokens
echo -e "${BAR_COLOR}${BAR}${RESET} ${PCT}% ctx | ${YELLOW}${COST_FMT}${RESET} | ⏱ ${MINS}m${SECS}s | ${DIM}tok ${TOTAL_TOKENS}${RESET}"
