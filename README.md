# StockerGen — 바닥설치형 스토커 NX 변수설계

입력 화면(WinForms)에서 조건을 넣으면 바닥설치형 스토커 어셈블리를 Siemens NX에 자동 생성하는 C# 솔루션입니다.
조건은 CSV 3장(조건표)으로 저장·불러오기 할 수 있습니다.
비표준 형상은 **템플릿 파트** 안에 두고, 프로그램은 템플릿을 복제해 Expression 값을 넣은 뒤 절대 좌표로 배치합니다.
조립 제약조건은 쓰지 않습니다.

기능 전체 목록은 [docs/FEATURES.md](docs/FEATURES.md)에 있습니다.

## 솔루션 구성

| 프로젝트 | 대상 | 역할 |
| --- | --- | --- |
| `StockerGen.Core` | net48 | 조건표 읽기, 검증, 배치 계산, BOM 출력. NX 의존성 없음 |
| `StockerGen.UI` | net48 WinForms | 입력 화면. 단독 실행(조건표 편집) 또는 NX 실행 시 첫 화면 |
| `StockerGen.Nx` | net48, x64 | 입력 화면을 띄운 뒤 NX Open으로 파트 복제, Expression 적용, 조립, CSYS 생성 |
| `StockerGen.TemplateGen` | net48, x64 | 템플릿 파트 24종을 NX에서 자동 생성 (Expression + 자리 표시 형상) |
| `StockerGen.DryRun` | net48 콘솔 | NX 없이 조건표 검증 + 배치/BOM 결과 확인 |

로직을 바꿀 때는 먼저 DryRun으로 `placements.csv`를 확인한 뒤 NX에서 실행하는 순서를 권장합니다.

## 대상 프레임워크

세 프로젝트 모두 **.NET Framework 4.8** (C# 9.0)입니다. 공통 설정은 `Directory.Build.props`에 있으며,
`Microsoft.NETFramework.ReferenceAssemblies` 패키지를 참조해 4.8 개발자 팩이 없는 PC에서도 `dotnet build`가 되도록 했습니다.
사내망 등에서 NuGet 접근이 막혀 있고 개발자 팩이 설치되어 있다면 이 파일의 PackageReference를 지워도 됩니다.

## 입력 화면

| 탭 | 내용 |
| --- | --- |
| 1. 기본 치수 | 상위 변수 입력. 오른쪽 평면 미리보기가 바로 바뀝니다 (빨강 = 개구부, 파랑 = 도어) |
| 2. 프로파일 | 프로파일 목록(이름, 종류, 템플릿 파일, 크기)과 L랙/R랙 위치별 지정. 셀 안쪽 크기, 남는 통로 폭, 외장 간격을 바로 표시 |
| 3. 셀 배치 | 왼쪽 표 + 오른쪽 정면도. **칠하기 모드**: 셀 종류(S/P/IO/E)를 고르고 칸을 클릭·드래그 (단 머리 = 그 단 전체, 열 머리 = 그 열 전체, 단축키 S/P/I/E). **오프셋 편집 모드**: 칸을 선택하고 ΔX/ΔZ(mm)를 넣어 격자 사이로 옮김 |
| 4. 외장 | ① 붙박이장(좌·우·하·상, L·R면 공통)과 ② 프레임 커버(기둥 선·스커트·트림, **L면/R면 따로**) 설정, ③ 셀 종류별 외장 컷팅, 끝면 도어·상부 커버, 추가 개구부(OPEN)/패널 없음(NONE) 표. 아래 외장 정면도(L면/R면)에서 컷팅 영역(빨간 점선)과 잘린 커버 확인 |
| 5. 실행 설정 | 템플릿 폴더, 결과 폴더, 작업 이름, 참조 세트. 없는 템플릿 파일을 바로 알려줍니다 |

- 값을 바꿀 때마다 아래 "검증 결과"가 갱신됩니다. 오류가 0이어야 **NX 생성** 버튼이 켜집니다.
- 열 수나 단 수를 줄이면 범위 밖 셀 지정은 사라집니다. 다시 늘리면 새 칸은 보관(S)입니다.
- 실행 설정과 마지막 조건표 폴더는 `StockerGen.settings`에 자동 저장되어 다음 실행 때 다시 나옵니다.
- NX로 생성하면 그때 쓴 조건표가 결과 폴더의 `input\`에 함께 저장됩니다. 나중에 "조건표 불러오기"로 열어 수정할 수 있습니다.
- `StockerGen.UI.exe`를 단독으로 실행하면 NX 없이 조건표만 편집·검증·저장합니다 (NX 생성 버튼 없음).

## 빠른 시작

### 1. DryRun (NX 불필요)

```
dotnet build src/StockerGen.DryRun -c Release
src\StockerGen.DryRun\bin\Release\net48\StockerGen.DryRun.exe samples\input
```

Visual Studio에서는 DryRun을 시작 프로젝트로 두고 명령줄 인수에 `samples\input` 경로를 넣어 실행합니다.

`samples/input/out/`에 `bom.csv`, `placements.csv`가 생깁니다. 샘플 조건표(10열 x 8단, 양쪽 랙)는 컴포넌트 595개, 고유 파트 15개를 만듭니다.

### 2. 템플릿 파트 만들기 (처음 한 번)

1. `dotnet build src/StockerGen.TemplateGen -c Release`
2. NX에서 **File > Execute > NX Open...** (Ctrl+U) → `StockerGen.TemplateGen.dll` 선택 → 템플릿 폴더 선택.
3. 24개 파트가 만들어집니다. 이미 있는 파일은 덮어쓸지(예), 없는 것만 만들지(아니요) 묻습니다. 직접 다듬은 템플릿을 지키려면 "아니요".
4. 각 파트에는 입력 Expression과 그 값으로 움직이는 단순 블록 형상, `CSYS_ORIGIN`, `MODEL` 참조 세트가 들어갑니다. 실제 형상으로 다듬어 쓰세요.

목록과 치수 규칙은 [docs/TEMPLATES.md](docs/TEMPLATES.md)에 있습니다. DryRun을 실행하면 배치가 넘기는 Expression이 템플릿 정의에 모두 있는지도 검사합니다.

### 3. NX 실행

1. 템플릿 파트가 템플릿 폴더에 있어야 한다 (위 2단계 또는 직접 모델링, 아래 "템플릿 규칙").
2. 빌드: `dotnet build src/StockerGen.Nx -c Release`
   - `UGII_BASE_DIR` 환경변수로 NX Open DLL을 찾습니다. 다른 경로면 `-p:NxManagedDir="...\NXBIN\managed"`를 붙입니다.
   - Visual Studio 2022에서 `StockerGen.sln`을 열어 빌드해도 됩니다.
3. NX에서 **File > Execute > NX Open...** (Ctrl+U) → `StockerGen.Nx.dll` 선택.
4. 입력 화면이 뜨면 값을 넣고, "5. 실행 설정" 탭에서 템플릿·결과 폴더를 지정한 뒤 **NX 생성**.
   - 서명하지 않은 DLL을 실행하려면 NX Open 저작(author) 라이선스가 필요합니다. 배포할 때는 DLL 서명을 검토하세요.
5. 결과: `{결과 폴더}\{작업 이름}\STK_TOP.prt`가 열린 상태로 끝나고, 같은 폴더에 `bom.csv`, `placements.csv`, `StockerGen.log`, `input\`(조건표)가 남습니다.

## 입력 (조건표)

엑셀에서 시트별로 **CSV UTF-8**로 저장합니다. `#`으로 시작하는 줄은 주석입니다.

- `GLOBAL.csv` — `NAME,VALUE,UNIT`. 상위 변수. 정의되지 않은 이름은 `Extra`로 보관됩니다.
- `CELL_MAP.csv` — `SIDE,TIER,C1..Cn`. 셀 코드 `S`(보관) `P`(퍼지) `IO`(입출고) `E`(빈 칸). 적지 않은 칸은 `S`.
- `PROFILE.csv` (선택) — `NAME,KIND,TEMPLATE,W,D,H`. 기둥·빔 프로파일 목록. 없으면 기본 프로파일(T_COLUMN 60x60, T_BEAM 40x40).
- `CELL_OFFSET.csv` (선택) — `SIDE,TIER,COL,DX,DZ`. 셀을 격자 위치에서 mm 단위로 옮깁니다. 아래 "셀 오프셋" 참고.
- `CASING.csv` — `FACE,COL_FROM,COL_TO,TIER_FROM,TIER_TO,TYPE`.
  - `L`/`R` 측면: `OPEN`(개구부) 또는 `NONE`(패널 없음)
  - `END_L`/`END_R` 끝면: `DOOR` 또는 `NONE`. 지정이 없으면 막힌 패널
  - `TOP`: `COVER` 또는 `NONE`. 지정이 없으면 커버

| 변수 | 의미 | 단위 |
| --- | --- | --- |
| N_COL / N_TIER | 열 수 / 단 수 | 개 |
| P_COL / P_TIER | 열 피치 / 단 피치 | mm |
| W_AISLE | 크레인 통로 폭 | mm |
| D_RACK | 랙 깊이 | mm |
| H_BASE / H_TOP | 1단 바닥 높이 / 최상단 위 여유 | mm |
| L_END_L / L_END_R | 양 끝 크레인 정지·정비 구간 | mm |
| RACK_SIDES | `L` / `R` / `LR` | - |
| PRF_{L,R}_{위치} | 위치별 프로파일 이름 (아래 "프로파일") | - |
| PORT_TYPE | IO 셀에 전달할 포트 유형 문자열 | - |
| OPEN_MARGIN | 외장 개구부 테두리 여유 | mm |
| MIN_P_COL / MIN_P_TIER | 검증용 최소 피치 (0이면 검사 안 함) | mm |
| CAB_{LEFT,RIGHT,BOTTOM,TOP} | 여유 공간 붙박이장 (L면·R면 공통) | TRUE·FALSE |
| CAS_COL / CAS_TIER | 외장 프로파일 열 수 / 단 수, L면·R면 공통 (열 0 = 사용 안 함) | 개 |
| W_CAS_V / W_CAS_H | 외장 세로 프로파일 폭 / 가로 프로파일 높이 (두 면 공통) | mm |
| COVER_COL_{L,R} / W_COVER_COL_{L,R} | 면별 기둥 선 커버 사용 / 폭 | TRUE·FALSE / mm |
| COVER_SKIRT_{L,R,END} / H_SKIRT_{L,R,END} | 면별(L면, R면, 끝면) 하부 스커트 사용 / 높이 | TRUE·FALSE / mm |
| COVER_TRIM_{L,R,END} / H_TRIM_{L,R,END} | 면별 상부 트림 사용 / 높이 | TRUE·FALSE / mm |
| COVER_CORNER | 네 모서리 커버 사용 (공통) | TRUE·FALSE |
| CUT_{S,P,IO} | 셀 종류별 외장 컷팅 사용 (기본: IO만 켬) | TRUE·FALSE |
| CUT_W_* / CUT_H_* / CUT_Z_* | 컷팅 폭 / 높이 / 셀 아래끝에서의 높이. 폭·높이 0 = 자동(셀 피치 - 2 x OPEN_MARGIN) | mm |
| MIN_COVER_PIECE | 커버를 자르고 남은 조각이 이보다 짧으면 만들지 않음 | mm |

이전 버전의 공통 키(CAB_L, CAB_R, CAB_B, CAB_T는 붙박이장 공통 키로, COVER_COL, W_COVER_COL, COVER_SKIRT, H_SKIRT, COVER_TRIM, H_TRIM)와 면별 외장 열·단 키(CAS_COL_L 등, L면 값을 씀)도 그대로 읽으며, 두 면(스커트·트림은 끝면 포함)에 같은 값으로 들어갑니다. 저장하면 현재 키로 바뀝니다.

## 프로파일

기둥·빔 단면(프로파일)은 종류마다 NX에서 직접 모델링한 템플릿 파트로 둡니다. 프로그램은 길이(L_COL / L_BEAM)만 바꿉니다.

- **목록** (`PROFILE.csv`, 입력 화면 "2. 프로파일" 위쪽): 이름, 종류(COL/BEAM), 템플릿 파일, 크기.
  - 기둥: W = 열 방향 폭, D = 깊이 방향 폭. 템플릿 원점 = 단면 중심(하단).
  - 빔: D = 깊이 방향 폭, H = 단면 높이. 템플릿 원점 = 빔 끝, 윗면이 단 바닥 높이.
  - 새 프로파일: `T_COLUMN.prt`(또는 `T_BEAM.prt`)를 복사해 단면만 바꾸고 L_COL(L_BEAM)으로 돌출 길이를 유지한 뒤 목록에 등록. "템플릿 폴더에서 추가" 버튼이 목록에 없는 파일을 찾아 줍니다.
- **위치별 지정** (GLOBAL의 `PRF_{L,R}_{위치}`): L랙/R랙 따로 기둥 앞·뒤·양 끝, 빔 앞·뒤·최하단·최상단. 양 끝·최하단·최상단을 비우면 앞/뒤 설정을 따르고, 앞/뒤도 비우면 목록의 첫 프로파일을 씁니다.
- **크기 반영**
  - 빔: 양쪽 기둥 폭(W)의 절반씩 짧아지고 그만큼 안쪽에서 시작합니다.
  - 셀: 폭 = 열 피치 - 양옆 기둥 W/2, 깊이 = 랙 깊이 - 앞·뒤 기둥 D/2. 원점도 그만큼 안쪽으로 옮깁니다.
  - 외장: 뒤 기둥이 랙 뒷면 밖으로 튀어나온 만큼(D/2) 외장 면을 바깥으로 밉니다 (외곽 폭이 늘어남).
  - 통로: 앞 기둥이 통로로 튀어나온 만큼 남는 통로 폭을 계산하고, 0 이하면 오류.
- 셀 폭·깊이가 0 이하가 되거나, 지정한 이름이 없거나 종류가 맞지 않으면 오류입니다.
- 이전 버전의 `PROFILE_COL`은 읽을 때 무시하고 기본 프로파일을 씁니다.

## 여유 공간 붙박이장

측면(L/R) 외장에서 랙 바깥의 여유 공간을 붙박이장 형상이 먼저 차지하고, 패널·커버류는 그 사이 영역에만 만듭니다.
**붙박이장은 L면·R면 공통**으로 한 번만 설정합니다. 커버류(기둥 선 커버 폭, 스커트·트림 높이)는 L면·R면·끝면 따로 설정하고, 모서리 커버는 공통입니다. 면별로 저장된 이전 파일(CAB_L_*, CAB_R_*)은 L면 값을 공통 값으로 읽습니다.

| 위치 | 크기 (폭 × 높이) | 조건 |
| --- | --- | --- |
| 좌측 | L_END_L × 전체 높이 | CAB_LEFT, L_END_L > 0 |
| 우측 | L_END_R × 전체 높이 | CAB_RIGHT, L_END_R > 0 |
| 하부 | 좌·우 붙박이장 사이 × H_BASE | CAB_BOTTOM, H_BASE > 0 |
| 상부 | 좌·우 붙박이장 사이 × H_TOP | CAB_TOP, H_TOP > 0 |

- 깊이 D_CAB는 랙 깊이(D_RACK)와 같게 넘깁니다. 몸체는 바깥 면에서 안쪽으로 들어옵니다.
- 좌·우가 전체 높이를 갖고, 하부·상부는 그 사이에 들어갑니다. 좌측을 끄면 하부·상부가 왼쪽 끝까지 늘어납니다.
- 붙박이장이 있으면: 측면 패널과 기둥 선 커버는 하부~상부 붙박이장 사이 높이만, 끝 구간 패널은 생략, 측면 스커트/트림은 생략됩니다. 개구부 높이(OPEN_Z)는 패널 아래끝 기준으로 다시 계산합니다.
- 모서리 커버는 붙박이장 모서리까지 전체 높이로 둡니다. 끝면(END_L/END_R)은 바뀌지 않습니다.
- NX에서는 별도 서브 어셈블리 `CABINET_ASY`로 묶입니다.

## 셀에 따른 외장 컷팅

셀 배치의 선반·포트 위치에 맞춰 그 셀 앞(랙 바깥면) 외장에 컷팅 영역을 만들고, 그 영역에 걸리는 외장 부품을 같이 자릅니다.

- **컷팅 영역** = 셀 종류별 자동 컷팅(CUT_IO 등, 셀 오프셋 반영) + CASING의 OPEN 행. 붙어 있는 영역(같은 높이로 옆 칸, 같은 폭으로 위 칸)은 하나로 합칩니다. 예: IO 두 칸이 나란하면 개구부 하나.
- **패널**: 컷팅이 걸리면 개구부 패널(T_PANEL_OPEN)이 됩니다. 개구부가 패널 경계를 넘으면 각 패널 안쪽으로 잘라 나눕니다(OPEN_X = 0 또는 OPEN_X + OPEN_W = W_PANEL 가능). 한 패널에 개구부가 여러 개면 개구부 사이 중간 높이에서 패널을 나눠(_A, _B ...) 조각마다 개구부 하나씩 둡니다.
- **기둥 선 커버**: 커버 폭에 컷팅이 걸리면 그 높이 구간을 비우고 위·아래 조각(_1, _2 ...)으로 나눕니다.
- **스커트·트림(측면)**: 띠 높이에 컷팅이 걸리면 그 가로 구간을 비우고 조각으로 나눕니다.
- MIN_COVER_PIECE보다 짧은 조각은 만들지 않습니다 (예: 하부 붙박이장과 개구부 사이 20mm 자투리).
- **붙박이장은 자르지 않습니다.** 컷팅 영역과 겹치면 경고만 합니다.
- 템플릿은 그대로입니다. 잘린 커버는 같은 템플릿에 짧아진 길이가 들어갑니다.

## 외장 프로파일 (열·단 분할)

외장 열 수와 단 수(L면·R면 공통)를 입력하면, 두 면 모두 붙박이장 사이 영역을 그 수만큼 균등하게 나눠 외장 프로파일을 놓습니다. 랙 열·단과는 독립입니다.

- **세로 프로파일**(`T_CAS_V`): 열 선마다 하나, 전체 높이. 양 끝 프로파일은 영역 안쪽에 붙습니다.
- **가로 프로파일**(`T_CAS_H`): 단 선마다, 세로 프로파일 사이 칸별로 하나.
- **패널**: 프로파일로 나뉜 칸마다 한 장(`{면}_PANEL_G{열}_{단}`). 컷팅이 걸리면 개구부 패널이 됩니다.
- 컷팅 영역에 걸린 프로파일은 커버처럼 조각으로 잘립니다 (MIN_COVER_PIECE보다 짧은 조각은 제외).
- 기둥 선 커버·스커트·트림은 그대로 둡니다.
- 열 수 0이면 이전처럼 랙 열 단위 패널을 만듭니다. 외장 프로파일을 쓰는 면에서는 NONE 규칙을 무시하고 경고합니다.
- 칸이 너무 촘촘해 패널 폭·높이가 0 이하가 되면 오류입니다.

## 외장 프레임 커버

패널 바깥에서 프레임을 덮는 커버를 템플릿으로 조립합니다. 형상은 모두 템플릿 안에 두고, 프로그램은 길이·높이·폭만 넘깁니다.

- **기둥 선 커버**: 측면(L/R)의 열 선(0~N_COL)마다 하나. 끝 구간 길이가 0이면 그 선은 모서리라 코너 커버가 대신합니다. 양옆 bay 모두 패널이 없으면(NONE) 만들지 않습니다.
- **모서리 커버**: 외곽 네 모서리.
- **하부 스커트 / 상부 트림**: 면마다 한 줄 (측면 전체 길이, 끝면 전체 폭). 도어가 있는 끝면과 NONE 끝면은 제외합니다 (도어 템플릿이 자체 테두리를 가진다고 봄).
- 스커트가 1단 개구부를 가리면 경고합니다.
- 평면 미리보기에서 검은 표시가 기둥 선·모서리 커버 위치입니다.

## 셀 오프셋 (행·열 사이 배치)

선반·포트를 격자 칸이 아닌 위치(예: 4단과 5단 사이)에 둘 때 씁니다.

- ΔX: 열 번호가 커지는 방향이 +, ΔZ: 위가 +. 좌·우 랙 모두 같은 의미입니다.
- 셀이 단 경계에 걸리면(빔 높이가 셀 높이 범위 안쪽에 들어오면) 그 bay의 **가로 빔(앞·뒤)을 만들지 않습니다**. 기둥은 그대로 둡니다.
- 겹치는 다른 셀은 자동으로 지우지 않고 경고만 합니다. 겹치는 칸은 빈 칸(E)으로 바꾸세요.
- ΔX 오프셋이 있으면 기둥과 간섭할 수 있다는 경고가 나옵니다. 오프셋 셀의 지지 구조(브래킷 등)는 셀 템플릿 안에서 처리해야 합니다.
- 랙 범위(가로 0~랙 길이, 높이 0~최상단)를 벗어나면 오류입니다.
- 컷팅이 켜진 셀(기본 IO)에 오프셋이 있으면 외장 컷팅 영역도 같이 옮겨지고, 걸리는 패널·커버가 다시 잘립니다.
- 셀 기준 CSYS도 오프셋 위치에 만들어집니다.

## 좌표계

- 전역 X: 열 진행 방향, `x = 0`은 1열 왼쪽 기둥 선
- 전역 Y: `0` = 크레인 통로 중심. 좌측 랙은 −Y, 우측 랙은 +Y
- 전역 Z: `0` = 바닥

## 템플릿 규칙

모든 템플릿은 **파트의 절대 좌표계 = 조립 기준점(CSYS_ORIGIN)** 이 되도록 모델링합니다.
프로그램은 이 원점을 계산된 위치/방향에 놓습니다.

- 로컬 X = 부품의 폭·길이 방향
- 로컬 Y = 안쪽(크레인 통로) 방향. 랙·패널 몸체는 로컬 −Y 쪽으로 뻗는다
- 로컬 Z = 위
- 단위 mm. Expression 이름은 아래 표와 정확히 같아야 함 (대소문자 무시). 문자열 값은 String 타입 Expression

| 파일 | Expression | 원점 |
| --- | --- | --- |
| `STK_ASSY.prt` | - (빈 어셈블리. TOP·서브 ASY 공용) | - |
| `STK_LAYOUT.prt` | 없으면 자동 생성 | 절대 원점 |
| `T_COLUMN.prt` | L_COL, PROFILE | 기둥 하단 중심 |
| `T_BEAM.prt` | L_BEAM | 빔 좌측 끝 (단 바닥 높이) |
| `T_CELL_STORE.prt` | W_CELL, D_CELL | 셀 좌하단, 통로 쪽 면 |
| `T_CELL_PURGE.prt` | W_CELL, D_CELL | 셀 좌하단, 통로 쪽 면 |
| `T_CELL_PORT.prt` | W_CELL, D_CELL, PORT_TYPE | 셀 좌하단, 통로 쪽 면 |
| `T_CELL_EMPTY.prt` | W_CELL | 셀 좌하단, 통로 쪽 면 |
| `T_RAIL.prt` | L_RAIL | 레일 시작점 (상부 레일은 X축 180° 뒤집어 배치) |
| `T_MAST.prt` | H_MAST | 마스트 하단 중심 |
| `T_CRANE_FIX.prt` | - (고정) | 주행 기준점 |
| `T_PANEL_SIDE.prt` | W_PANEL, H_PANEL | 패널 좌하단, 안쪽 면 |
| `T_PANEL_OPEN.prt` | W_PANEL, H_PANEL, OPEN_X, OPEN_Z, OPEN_W, OPEN_H | 패널 좌하단, 안쪽 면 (OPEN_X/Z = 개구부 좌하단) |
| `T_DOOR.prt` | W_DOOR, H_DOOR | 끝면 좌하단, 안쪽 면 |
| `T_TOP_COVER.prt` | L_COVER, W_COVER | 커버 좌측 앞 하단 (X = 길이, Y = 폭) |
| `T_CAB_SIDE.prt` | W_CAB, H_CAB, D_CAB, POS(문자열 XMIN/XMAX) | 바깥 면 좌하단. 몸체는 안쪽(로컬 +Y)으로 D_CAB |
| `T_CAB_BOTTOM.prt` | W_CAB, H_CAB, D_CAB | 바깥 면 좌하단. 몸체는 안쪽으로 D_CAB (랙 기둥을 피하는 형상은 템플릿에서) |
| `T_CAB_TOP.prt` | W_CAB, H_CAB, D_CAB | 바깥 면 좌하단 (= 최상단 높이). 몸체는 안쪽으로 D_CAB |
| `T_CAS_V.prt` | L_PRF, W_PRF | 외장 세로 프로파일. 폭 중심 하단, 패널 안쪽 면 (몸체는 안쪽 +Y) |
| `T_CAS_H.prt` | L_PRF, W_PRF | 외장 가로 프로파일. 왼쪽 끝 높이 중심, 패널 안쪽 면 (몸체는 안쪽 +Y) |
| `T_COVER_COL.prt` | H_CVR, W_CVR | 커버 중심선 하단, 패널 안쪽 면 기준 (몸체는 패널 바깥) |
| `T_COVER_CORNER.prt` | H_CVR | 모서리 하단. 로컬 +X, +Y 사분면이 스토커 안쪽 |
| `T_COVER_SKIRT.prt` | L_CVR, H_CVR | 면 좌하단, 패널 안쪽 면 기준 (X = 길이) |
| `T_COVER_TRIM.prt` | L_CVR, H_CVR | 트림 좌하단 (= 전체 높이 - H_CVR), 패널 안쪽 면 기준 |

템플릿에 없는 Expression은 경고만 남기고 넘어갑니다.

## 코드 이름 규칙

- 함수: 소문자 + 밑줄, 역할별 접두어로 시작.

  | 접두어 | 역할 | 예 |
  | --- | --- | --- |
  | get_ | 값 계산·조회 (돌려줌) | get_cell_box, get_tier_z |
  | set_ | 상태·값 변경 | set_offset, set_expressions |
  | chk_ | 검사 (bool 또는 검증 결과) | chk_config, chk_overlap |
  | make_ | 새로 만들기 | make_layout, make_part |
  | add_ | 목록·배치에 추가 | add_rack, add_placement |
  | load_ / save_ | 파일·설정 읽기 / 쓰기 | load_config, save_bom |
  | read_ / write_ | 화면 값 읽기 / 로그 쓰기 | read_global, write_warn |
  | draw_ / show_ / refresh_ | 그리기 / 메시지·화면 표시 / 화면 갱신 | draw_label, show_summary, refresh_cell_grid |
  | on_ | 이벤트 처리 | on_global_changed |

- 예외: NX가 이름으로 찾는 진입점 `Main`, `GetUnloadOption`과 .NET 재정의(`OnPaint`, `Equals`, `ToString` 등)는 원래 이름을 유지합니다.
- WinForms: Form은 `frm_`(frm_main), UserControl·사용자 정의 컨트롤은 `uc_`(uc_profile, uc_plan_view). 컨트롤 변수는 `_` + camelCase(`_templateDir`, `_cellGrid`, `_btnGenerate`).
- 클래스·속성·필드(컨트롤 제외)는 C# 기본 표기(PascalCase)를 유지합니다.

## 확장 방법

- **셀 종류 추가**: `CellCode`에 코드 추가 → `LayoutBuilder.get_cell_variant`에 템플릿 연결 → 템플릿 파트 추가.
- **새 부품군 추가**: `Templates`에 이름 추가 → `LayoutBuilder`에 `add_...` 함수 추가. NX 쪽은 고칠 필요 없음.
- **NX API 버전 차이**: NX Open 호출은 `NxHelper.cs`와 `EntryPoint.cs`(입력 화면을 NX 창에 붙이는 `NXOpenUI.FormUtilities` 두 줄)에만 있습니다. `AddComponent`는 NX 버전에 따라 마지막에 bool 인자가 붙은 오버로드만 있을 수 있습니다.

## 현재 범위와 남은 일

- 프로그램이 만드는 것: 랙 프레임, 셀 모듈, 크레인 레일·마스트(길이·높이), 외장 패널·도어·상부 커버, 셀 CSYS, BOM.
- 수동 영역: 퍼지 배관, 케이블 덕트, 전장 라우팅, 1회성 보강재.
- 미구현: 크레인 이송 영역과 셀의 간섭 체크.
- **템플릿 생성(TemplateGen)에서 확인이 필요한 부분**: 새 파트는 표준 `model-plain-1-mm-template.prt`로 만들고 실패하면 빈 템플릿으로 다시 만듭니다. 블록 원점을 Expression(OPEN_X 등)에 연결하는 `BlockFeatureBuilder.OriginPoint`가 NX 버전에 없으면 경고가 나오며, 그때는 `T_PANEL_OPEN`의 개구부 블록 원점을 NX에서 직접 Expression으로 연결해야 합니다.
- **NX에서 검증이 필요한 부분**: `StockerGen.Nx`는 NX Open 환경에서 빌드·실행 테스트를 하지 않았습니다. 같은 템플릿을 여러 변형으로 복제(Open → Save As 반복)하는 흐름과, `AddComponent` 시그니처를 사용 중인 NX 버전에서 먼저 확인하세요. Core·UI·DryRun은 .NET Framework 4.8 참조 어셈블리로 컴파일하고 Mono에서 실행해 확인했습니다 (입력 화면 표시, 셀 칠하기, 개구부 자동 추가, 열/단 변경, 조건표 저장 후 다시 읽기). Windows 실제 화면에서는 글꼴과 여백이 조금 다를 수 있습니다.
