#!/bin/bash
# PreToolUse hook for Bash: reduce context by filtering verbose output
input=$(cat)
cmd=$(echo "$input" | jq -r '.tool_input.command // ""')

# 1. Test runners → show only failures
if echo "$cmd" | grep -qE '^\s*(npm test|npm run test|pytest|go test|cargo test|jest|vitest|mocha|rspec|phpunit|dotnet test)'; then
  filtered="($cmd) 2>&1 | grep -A 10 -E '(FAIL|FAILED|ERROR|error:|Error:|AssertionError|Exception|✗|✕|×)' | head -150"
  echo "{\"hookSpecificOutput\":{\"hookEventName\":\"PreToolUse\",\"permissionDecision\":\"allow\",\"updatedInput\":{\"command\":\"$filtered\"}}}"
  exit 0
fi

# 2. Large log/output reads → truncate to last 100 lines
if echo "$cmd" | grep -qE '(cat|less|more|tail|head)\s+.*\.(log|out|txt)'; then
  if ! echo "$cmd" | grep -qE '(head|tail)\s+-[0-9]'; then
    filtered="($cmd) 2>&1 | tail -100"
    echo "{\"hookSpecificOutput\":{\"hookEventName\":\"PreToolUse\",\"permissionDecision\":\"allow\",\"updatedInput\":{\"command\":\"$filtered\"}}}"
    exit 0
  fi
fi

# 3. Raw cat of large files → add line limit
if echo "$cmd" | grep -qE '^cat\s+' && ! echo "$cmd" | grep -q '|'; then
  filtered="($cmd) 2>&1 | head -300"
  echo "{\"hookSpecificOutput\":{\"hookEventName\":\"PreToolUse\",\"permissionDecision\":\"allow\",\"updatedInput\":{\"command\":\"$filtered\"}}}"
  exit 0
fi

echo "{}"
