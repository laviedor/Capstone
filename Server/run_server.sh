#!/bin/bash
# 게임 서버를 백그라운드로 켠다. ssh 쉘을 닫아도 계속 돌아간다 (nohup + setsid 로 터미널에서 떼어 냄)
#   사용: ./run_server.sh
#   출력은 server.log 에 이어서 쌓인다. 끄기: ./terminate_server.sh
#   이미 돌고 있으면 새로 켜지 않는다. root 로 실행하면 seo 계정으로 바꿔서 켠다

DIR="$(cd "$(dirname "$0")" && pwd)"
OWNER="seo"
LOG="$DIR/server.log"
NODE="$(command -v node || echo /usr/bin/node)"

# 파일 주인(seo)이 아닌 root 로 켜면 로그와 파일 권한이 꼬이므로 계정을 바꿔 다시 실행한다
if [ "$(id -u)" = "0" ]; then
  exec sudo -H -u "$OWNER" bash "$DIR/$(basename "$0")" "$@"
fi

# 이 폴더에서 돌고 있는 node server.js 의 PID 들
running_pids() {
  for pid in $(pgrep -x node); do
    if [ "$(readlink "/proc/$pid/cwd" 2>/dev/null)" = "$DIR" ] &&
       tr '\0' ' ' < "/proc/$pid/cmdline" 2>/dev/null | grep -q 'server\.js'; then
      echo "$pid"
    fi
  done
}

PIDS="$(running_pids)"
if [ -n "$PIDS" ]; then
  echo "이미 실행 중입니다 (PID: $(echo $PIDS)). 다시 켜려면 먼저 ./terminate_server.sh"
  exit 1
fi

cd "$DIR" || exit 1
echo "===== $(date '+%Y-%m-%d %H:%M:%S') server start =====" >> "$LOG"
nohup setsid "$NODE" server.js >> "$LOG" 2>&1 < /dev/null &

# 바로 죽지 않았는지 (포트 충돌, DB 연결 실패, 문법 오류 등) 잠깐 지켜본다
sleep 3
PIDS="$(running_pids)"
if [ -z "$PIDS" ]; then
  echo "서버가 켜지자마자 꺼졌습니다. 로그의 마지막 부분:"
  tail -n 20 "$LOG"
  exit 1
fi

echo "서버를 켰습니다 (PID: $(echo $PIDS)). 로그: tail -f $LOG"
tail -n 5 "$LOG"
