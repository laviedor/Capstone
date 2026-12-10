const path = require('path');

// .env 파일이 있으면 환경 변수로 읽음 (먼저 읽은 값이 우선, 둘 다 git 에 올라가지 않음)
//   .env    : 서버 설정을 바꿀 때만 (PORT, PUBLIC_URL, STEAM_API_KEY 등), 없어도 됨
//   DB/.env : DB 비밀번호, docker-compose.yml 과 같이 쓴다 (DB/.env_example 참고)
for (const file of ['.env', 'DB/.env']) {
  try {
    process.loadEnvFile(path.join(__dirname, '..', file));
  } catch (err) {
    if (err.code !== 'ENOENT') throw err;
  }
}

const PORT = Number(process.env.PORT) || 7777;

// 서버 설정값
module.exports = {
  PORT,                                             // UDP(게임), HTTP(웹 확인, 로그인) 공통 포트
  CHAT_PORT: Number(process.env.CHAT_PORT) || 7778, // TCP(채팅) 포트
  TIMEOUT_MS: 5000,        // 이 시간 동안 소식이 없으면 접속 종료로 처리
  PRUNE_INTERVAL_MS: 1000, // 접속 종료 검사 주기
  KICKED_TTL_MS: 60000,    // 끊긴 세션 ID를 기억하는 시간
  MAX_NAME_LENGTH: 32,     // 사용자명 최대 길이
  MAX_CHAT_LENGTH: 200,    // 채팅 메시지 최대 길이
  MAX_LINE_LENGTH: 4096,   // 채팅(TCP) 한 줄 최대 길이, 넘으면 연결을 끊음
  MAX_BUILDINGS: 2000,     // 월드 하나에 지을 수 있는 건물 수
  MAX_CELL: 10000,         // 건물 칸 좌표 범위 (-MAX_CELL ~ MAX_CELL)
  MAX_TILES: 20000,        // 마을 하나에서 잔디가 아닌 바닥 칸(삽으로 바꾼 칸) 수

  // 월드: 접속자는 항상 월드 하나에 있고, 같은 월드에 있는 사람과 건물만 보인다
  MULTIVERSE: 0,           // 월드 id 0 은 광장(모두가 같이 쓰는 곳), 그 외의 월드 id 는 그 유저(id)의 개인 마을

  // 재화, 건물 수확 (서버가 기준, 클라이언트는 서버가 알려 준 값을 보여 준다)
  // 가입하면 받는 재화: 튜토리얼(내 집 → 대장간 → 삽 → 페인트붓)을 마칠 만큼
  //   필요한 양: 나무 150+120+150+100 = 520, 돌 180+100 = 280, 골드 50+200 = 250 (탐색에서 캔 것은 덤)
  STARTING_RESOURCES: { wood: 540, stone: 300, gold: 300 },
  MAX_RESOURCE: 2000000000,   // 재화 한 종류를 가질 수 있는 최대 수량 (클라이언트 int 범위 안)
  DEMOLISH_REFUND_RATE: 0.9,  // 철거하면 돌려받는 건설 비용 비율 (클라이언트 BuildingDemolition 과 같게 유지)
  HARVEST_GRACE_MS: 1500,     // 건물 수확을 이만큼 일찍 요청해도 받아 줌 (클라이언트의 수확 버튼이 먼저 뜬 경우의 여유)

  // 채집 (필드의 자원 노드, 채집 타이머)
  GATHER_SPACING_RATE: 0.8,  // 같은 종류 노드를 연달아 캘 때의 최소 간격 = 채집 시간 x 이 값 (통신 지연 여유)
  EXPEDITION_GRACE_MS: 1500, // 채집 타이머 보상을 이만큼 일찍 요청해도 받아 줌 (클라이언트가 먼저 끝났다고 보는 경우의 여유)
  MAX_ZONE_LENGTH: 32,       // 구역 이름 최대 길이

  // 다른 플레이어 표시 (positions.js): 좌표를 UDP 뿐 아니라 채팅 연결(TCP)로도 주고받는다
  MAX_COORD: 100000,             // 좌표 범위 (-MAX_COORD ~ MAX_COORD)
  POSITION_MIN_INTERVAL_MS: 40,  // 한 사람이 채팅 연결로 보내는 좌표를 이보다 자주 받지는 않는다
  LEGACY_RELAY_INTERVAL_MS: 200, // 예전 클라이언트가 UDP 로 보낸 좌표를 채팅 연결로 옮겨 전하는 간격
  UDP_FRESH_MS: 2500,            // 이 시간 안에 UDP 좌표가 왔으면 그 사람의 UDP 는 살아 있는 것으로 본다 (1초마다 오는 것이 정상)
  CHAT_IDLE_TIMEOUT_MS: 20000,   // 새 클라이언트(5초마다 ping)의 채팅 연결에서 이 시간 동안 아무것도 오지 않으면 끊긴 것으로 본다
  CHAT_IDLE_CHECK_MS: 5000,      // 위 검사를 하는 주기

  // 로그인
  PUBLIC_URL: (process.env.PUBLIC_URL || '').replace(/\/+$/, ''), // Steam 로그인 후 브라우저가 돌아올 이 서버 주소, 비우면 게임이 접속해 온 주소를 그대로 사용
  STEAM_API_KEY: process.env.STEAM_API_KEY || '', // 있으면 가입할 때 Steam 프로필 이름을 닉네임으로 사용
  LOGIN_TTL_MS: 10 * 60 * 1000, // Steam 로그인을 끝내야 하는 시간
  MAX_PENDING_LOGINS: 1000,     // 동시에 진행 중일 수 있는 로그인 수
  SESSION_TTL_DAYS: 30,         // 세션 토큰 유효 기간
  KICK_GRACE_MS: 3000,          // 중복 로그인으로 끊는 접속이 이 시간 안에 스스로 닫지 않으면 서버가 닫음
  MAX_NICKNAME_LENGTH: 20,      // DB users.nickname 최대 길이
  MAX_TOKEN_LENGTH: 128,        // 세션 토큰 최대 길이 (채팅 서버 입장 메시지 검사용)

  // Guest 로그인 (아이디 + 비밀번호, 아이디가 곧 닉네임)
  GUEST_ID_PATTERN: /^[A-Za-z0-9_가-힣]{2,16}$/, // 영문, 숫자, 한글, _ 로 2~16자
  MIN_PASSWORD_LENGTH: 4,
  MAX_PASSWORD_LENGTH: 64,
  MAX_LOGIN_FAILURES: 10,                 // 같은 곳(IP)에서 한 아이디의 비밀번호를 이만큼 틀리면
  LOGIN_FAILURE_WINDOW_MS: 5 * 60 * 1000, //   이 시간이 지날 때까지 그 아이디로 로그인할 수 없음
  MAX_SIGNUPS_PER_IP: 20,                 // 같은 곳(IP)에서 만들 수 있는 Guest 계정 수
  SIGNUP_WINDOW_MS: 60 * 60 * 1000,       //   (이 시간마다)

  // 친구, 1:1 채팅
  MAX_FRIENDS: 100,        // 한 사람이 둘 수 있는 친구 수
  MAX_FRIEND_REQUESTS: 50, // 한 사람이 보내 둘 수 있는 친구 요청 수, 받아 둘 수 있는 친구 요청 수 (수락, 거절 전의 것)
  DM_PAGE_SIZE: 50,        // 1:1 채팅을 한 번에 불러오는 개수

  // MySQL (DB/docker-compose.yml)
  DB: {
    host: process.env.DB_HOST || '127.0.0.1',
    port: Number(process.env.DB_PORT) || 3307,
    user: process.env.DB_USER || 'village',
    password: process.env.DB_PASSWORD || process.env.MYSQL_PASSWORD || '', // 따로 정하지 않으면 DB/.env 의 MYSQL_PASSWORD
    database: process.env.DB_NAME || 'village',
  },
};
