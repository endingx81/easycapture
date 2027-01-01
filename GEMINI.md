# EasyCapture 개발 기록

## v1.0.6 체크박스 체크 글리프 교체 (2027-01-01)
- 체크 모양을 손으로 그린 흰 선(DrawLines)으로 그리지 말 것. 파란 채움은
  유지하고 Segoe MDL2 Assets CheckMark(U+E73E, 중간 상태는 U+E73C)를
  흰색·박스 중앙·ClearTypeGridFit으로 그린다. 구현은 SettingsForm.cs
  BlueCheckBox.OnPaint. 라디오 버튼은 기존 그대로 둔다.
- 버전 1.0.5 -> 1.0.6 (EasyCapture.csproj, build.ps1 기본값).
  트레이/오버레이 동작 무변경.
- 검증: dotnet build Release 경고 0/오류 0, selftest(사용자 세션)
  SELFTEST OK. 격리 테스트 복사본(D:\tmp\ec106, 뮤텍스/신호/
  settings.jsox 격리, 사용자 트레이 인스턴스 무접촉) 설정 창
  캡처·확대본으로 글리프 모양 직접 확인. 테스트 후 시작프로그램
  Run 값과 settings.json 해시를 원래대로 복원했다.
- 배포: build.ps1(publish + package_dist -Register, Scope user)
  Setup 714,180 / Setup.zip 483,909 (dist 2개만). programs 병합
  배포(EasyCapture 항목, 구 v1.0.5 서버 파일 삭제, 수동 파일 보존,
  라이브 200·크기·해시 확인). GitHub 릴리즈 v1.0.6
  (Setup.exe + Setup.zip). 설치·실기 확인은 사용자 몫.
- 설치 완료 전 프로그램 실행 금지: easyinstall --register/
  --unregister는 창 없이 처리하고, 설치 완료 화면에서만 실행한다.
