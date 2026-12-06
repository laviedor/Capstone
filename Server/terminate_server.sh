#!/bin/bash
# run_server.sh 로 켠 게임 서버를 끈다 (이 폴더에서 돌고 있는 node server.js 만 대상)
#   사용: ./terminate_server.sh
#   먼저 정상 종료(TERM)를 요청하고, 10초 안에 안 꺼지면 강제 종료(KILL)한다
#   접속 중인 사람은 모두 끊긴다

DIR="$(cd "$(dirname "$0")" && pwd)"
LOG="$DIR/server.log"

running_pids() {
  for pid in $(pgrep -x node); do
    if [ "$(readlink "/proc/$pid/cwd" 2>/dev/null)" = "$DIR" ] &&
       tr '\0' ' ' < "/proc/$pid/cmdline" 2>/dev/null | grep -q 'server\.js'; then
      echo "$pid"
    fi
  done
}

PIDS="$(running_pids)"
if [ -z "$PIDS" ]; then
  echo "실행 중인 서버가 없습니다."
  exit 0
fi

echo "서버를 끕니다 (PID: $(echo $PIDS))"
kill $PIDS 2>/dev/null || { echo "끌 권한이 없습니다. 서버를 켠 계정(seo)이나 root 로 실행해 주세요."; exit 1; }

for i in $(seq 1 20); do
  [ -z "$(running_pids)" ] && break
  sleep 0.5
done

LEFT="$(running_pids)"
if [ -n "$LEFT" ]; then
  echo "10초 안에 꺼지지 않아 강제 종료합니다 (PID: $(echo $LEFT))"
  kill -9 $LEFT 2>/dev/null
  sleep 1
fi

if [ -n "$(running_pids)" ]; then
  echo "서버를 끄지 못했습니다."
  exit 1
fi

echo "===== $(date '+%Y-%m-%d %H:%M:%S') server stop =====" >> "$LOG" 2>/dev/null
echo "서버를 껐습니다."
