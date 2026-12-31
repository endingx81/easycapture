# EasyCapture

지정된 단축키를 누르면 화면을 캡처해 지정 폴더에 저장하는 Windows 트레이 프로그램입니다.

- 다운로드: https://ai-open.kr/programs/ (EasyCapture 카드)
- 소스: https://github.com/endingx81/easycapture

## 캡처 방식 (기본 단축키)

**기본 캡처 버튼은 `PrintScreen`** 입니다. 설정에서 체크버튼(라디오)으로 고른
기본 방식(전체화면/현재창/특정창/구역설정)이 PrintScreen으로 실행되며,
Windows 캡처 도구보다 EasyCapture가 먼저 가로챕니다. 기본 단축키 자체도
설정에서 다른 키로 바꿀 수 있습니다. 켜기/끄기 옵션은 체크박스로 표시됩니다.

| 방식 | 기본 단축키 | 설명 |
| --- | --- | --- |
| 전체화면 | `Ctrl+Alt+1` | 다중 모니터 전체(가상 화면) 캡처 |
| 현재창 | `Ctrl+Alt+2` | 지금 활성화된 창 캡처 |
| 특정창 | `Ctrl+Alt+3` | 화면에서 창을 클릭해 선택 (가려진 창도 시도, `Esc` 취소) |
| 구역설정 | `Ctrl+Alt+4` | 드래그로 구역 선택 (크기 표시, `Esc` 취소) |

단축키는 설정 창에서 칸을 클릭하고 원하는 키 조합을 눌러 바꿀 수 있습니다.
다른 프로그램과 충돌하면 알림으로 알려줍니다.

## 설정

트레이 아이콘 우클릭 → **설정** (또는 아이콘 더블클릭, 프로그램 다시 실행).

- 저장 폴더 (기본: `사진\EasyCapture`)
- 이미지 형식 PNG / JPG, 파일명 패턴 (기본 `EasyCapture_{yyyyMMdd}_{HHmmss}_{mode}`)
- 캡처 후 클립보드 복사, 캡처 후 알림은 기본 꺼짐 (설정 체크박스로 켜면 알림 클릭 시 저장 파일 위치 열기)
- 윈도우 시작 시 자동 실행 (시작프로그램 등록 켜고 끄기)
- 업데이트 자동 확인 (기본 꺼짐 — 트레이/설정의 **업데이트 확인** 버튼으로 수동 확인)
- 설정 파일: `%APPDATA%\EasyCapture\settings.json`

업데이트는 https://ai-open.kr/programs/versions.json 의 `easycapture` 항목을 확인해
새 버전이면 설치 파일을 내려받아 해시를 검증한 뒤 설치합니다.

## 빌드

Windows 10/11 64비트, .NET 8 SDK 필요. 배포본은 프레임워크 의존 단일 파일이라
실행 PC에 .NET 8 데스크톱 런타임이 필요합니다 (없으면 실행 시 설치 안내가 뜹니다).

```powershell
.\build.ps1
```

`dist\EasyCapture_v<버전>_Setup.exe` 와 `Setup.zip` 이 생성됩니다
(easyinstall 기반, 사용자 범위 설치 `%LocalAppData%\Programs\EasyCapture`).

무인 검증:

```powershell
EasyCapture.exe --selftest D:\tmp\easycapture-selftest
```

전체화면 캡처/PNG 유효성, 설정 왕복, 단축키 등록, 시작프로그램 레지스트리 경로를
검사하고 `selftest.log`와 종료코드로 결과를 남깁니다.

## 라이선스

MIT
