# 템플릿 파트 목록

`StockerGen.TemplateGen.dll`이 NX에서 아래 24개 파트를 만듭니다. 기둥·빔 프로파일은 종류마다 파트를 따로 둡니다: 기본 `T_COLUMN` / `T_BEAM`을 복사해 단면만 실제 형상으로 바꾸고, 길이 Expression(L_COL / L_BEAM)은 그대로 둔 뒤 `PROFILE.csv`에 등록합니다. 이 문서는 `src/StockerGen.Core/Layout/TemplateCatalog.cs`의 정의를 그대로 옮긴 것입니다.

- **입력 Expression**: 생성 프로그램이 변형마다 값을 넣습니다. 이름을 바꾸면 안 됩니다.
- **형상 고정 치수**: 판 두께 등. 템플릿에서 자유롭게 고쳐도 됩니다.
- **형상**: 자리 표시용 단순 블록입니다. 위치·길이가 Expression 식으로 연결되어 있으며, 실제 비표준 형상으로 다듬어 쓰면 됩니다. 다듬을 때도 입력 Expression으로 치수가 움직이게 유지해야 합니다.
- 좌표: 절대 원점 = 조립 기준점, 로컬 X = 폭/길이, 로컬 Y = 안쪽(통로 쪽), 로컬 Z = 위. y = 0 은 외장 패널 안쪽 면.

![템플릿 형상 미리보기](templates_preview.png)

## STK_ASSY

빈 어셈블리 (최상위, 서브 ASY 공용)

## STK_LAYOUT

레이아웃 파트 (상위 변수와 셀 CSYS는 생성 프로그램이 만든다)

## T_COLUMN

기본 기둥(COL_STD). 원점 = 기둥 하단 중심. 다른 프로파일은 이 파일을 복사해 단면만 바꾼다

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_COL | 4500 | mm |

형상 고정 치수: COL_W = 60

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| COLUMN | -COL_W/2, -COL_W/2, 0 | COL_W, COL_W, L_COL |  |

## T_BEAM

기본 빔(BEAM_STD). 원점 = 빔 좌측 끝, 윗면이 단 바닥 높이. 다른 프로파일은 이 파일을 복사해 단면만 바꾼다

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_BEAM | 500 | mm |

형상 고정 치수: BEAM_D = 40, BEAM_H = 40

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| BEAM | 0, -BEAM_D/2, -BEAM_H | L_BEAM, BEAM_D, BEAM_H |  |

## T_CELL_STORE

보관 선반. 원점 = 셀 좌하단, 통로 쪽 면

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CELL | 500 | mm |
| D_CELL | 600 | mm |

형상 고정 치수: SHELF_T = 8, SHELF_GAP = 30, SHELF_FRONT = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| SHELF | SHELF_GAP, -D_CELL+SHELF_FRONT, 0 | W_CELL-2*SHELF_GAP, D_CELL-2*SHELF_FRONT, SHELF_T |  |

## T_CELL_PURGE

퍼지 선반. 보관 선반 + 뒤쪽 퍼지 유닛 자리

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CELL | 500 | mm |
| D_CELL | 600 | mm |

형상 고정 치수: SHELF_T = 8, SHELF_GAP = 30, SHELF_FRONT = 20, PURGE_W = 100, PURGE_D = 60, PURGE_H = 40

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| SHELF | SHELF_GAP, -D_CELL+SHELF_FRONT, 0 | W_CELL-2*SHELF_GAP, D_CELL-2*SHELF_FRONT, SHELF_T |  |
| PURGE_UNIT | W_CELL/2-PURGE_W/2, -D_CELL+SHELF_FRONT, SHELF_T | PURGE_W, PURGE_D, PURGE_H |  |

## T_CELL_PORT

입출고 포트. 선반 + 양쪽 가이드

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CELL | 500 | mm |
| D_CELL | 600 | mm |
| PORT_TYPE | OHT | 문자열 |

형상 고정 치수: SHELF_T = 8, SHELF_GAP = 30, SHELF_FRONT = 20, GUIDE_W = 20, GUIDE_H = 60

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| SHELF | SHELF_GAP, -D_CELL+SHELF_FRONT, 0 | W_CELL-2*SHELF_GAP, D_CELL-2*SHELF_FRONT, SHELF_T |  |
| GUIDE_L | SHELF_GAP, -D_CELL+SHELF_FRONT, SHELF_T | GUIDE_W, D_CELL-2*SHELF_FRONT, GUIDE_H |  |
| GUIDE_R | W_CELL-SHELF_GAP-GUIDE_W, -D_CELL+SHELF_FRONT, SHELF_T | GUIDE_W, D_CELL-2*SHELF_FRONT, GUIDE_H |  |

## T_CELL_EMPTY

빈 칸 (보강 바)

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CELL | 500 | mm |

형상 고정 치수: BRACE = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| BRACE | 0, -BRACE, 0 | W_CELL, BRACE, BRACE |  |

## T_RAIL

주행 레일. 원점 = 레일 시작점 중심

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_RAIL | 7400 | mm |

형상 고정 치수: RAIL_W = 80, RAIL_H = 60

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| RAIL | 0, -RAIL_W/2, 0 | L_RAIL, RAIL_W, RAIL_H |  |

## T_MAST

마스트. 원점 = 마스트 하단 중심

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| H_MAST | 4500 | mm |

형상 고정 치수: MAST_W = 200, MAST_D = 300

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| MAST | -MAST_W/2, -MAST_D/2, 0 | MAST_W, MAST_D, H_MAST |  |

## T_CRANE_FIX

주행부·캐리지 (고정 형상)

형상 고정 치수: CAR_L = 900, CAR_W = 600, CAR_H = 250, CAR_Z = 60

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| CARRIAGE | -CAR_L/2, -CAR_W/2, CAR_Z | CAR_L, CAR_W, CAR_H |  |

## T_PANEL_SIDE

막힌 패널. 원점 = 패널 좌하단, 안쪽 면

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_PANEL | 500 | mm |
| H_PANEL | 3600 | mm |

형상 고정 치수: PANEL_T = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| PANEL | 0, -PANEL_T, 0 | W_PANEL, PANEL_T, H_PANEL |  |

## T_PANEL_OPEN

개구부 패널. OPEN_X/OPEN_Z = 개구부 좌하단 (패널 로컬)

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_PANEL | 500 | mm |
| H_PANEL | 3600 | mm |
| OPEN_X | 20 | mm |
| OPEN_Z | 20 | mm |
| OPEN_W | 460 | mm |
| OPEN_H | 410 | mm |

형상 고정 치수: PANEL_T = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| PANEL | 0, -PANEL_T, 0 | W_PANEL, PANEL_T, H_PANEL |  |
| OPENING | OPEN_X, -PANEL_T-1, OPEN_Z | OPEN_W, PANEL_T+2, OPEN_H | 빼기 (개구부) |

## T_DOOR

끝면 도어. 원점 = 끝면 좌하단, 안쪽 면

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_DOOR | 2100 | mm |
| H_DOOR | 4500 | mm |

형상 고정 치수: PANEL_T = 20, HANDLE_OFF = 150

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| DOOR | 0, -PANEL_T, 0 | W_DOOR, PANEL_T, H_DOOR |  |
| HANDLE | W_DOOR/2+HANDLE_OFF, -PANEL_T-40, H_DOOR/2-100 | 30, 40, 200 |  |

## T_TOP_COVER

상부 커버. 원점 = 좌측 앞 하단 (X = 길이, Y = 폭)

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_COVER | 7400 | mm |
| W_COVER | 2100 | mm |

형상 고정 치수: COVER_T = 10

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| TOP_COVER | 0, 0, 0 | L_COVER, W_COVER, COVER_T |  |

## T_CAB_SIDE

좌·우 끝 구간 붙박이장. POS = XMIN/XMAX

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CAB | 1200 | mm |
| H_CAB | 4500 | mm |
| D_CAB | 600 | mm |
| POS | XMIN | 문자열 |

형상 고정 치수: PANEL_T = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| CABINET | 0, -PANEL_T, 0 | W_CAB, D_CAB, H_CAB |  |

## T_CAB_BOTTOM

1단 아래 붙박이장

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CAB | 5000 | mm |
| H_CAB | 400 | mm |
| D_CAB | 600 | mm |

형상 고정 치수: PANEL_T = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| CABINET | 0, -PANEL_T, 0 | W_CAB, D_CAB, H_CAB |  |

## T_CAB_TOP

최상단 위 붙박이장

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| W_CAB | 5000 | mm |
| H_CAB | 500 | mm |
| D_CAB | 600 | mm |

형상 고정 치수: PANEL_T = 20

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| CABINET | 0, -PANEL_T, 0 | W_CAB, D_CAB, H_CAB |  |

## T_CAS_V

외장 세로 프로파일. 원점 = 폭 중심 하단, 패널 안쪽 면 (몸체는 안쪽 +Y)

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_PRF | 3600 | mm |
| W_PRF | 40 | mm |

형상 고정 치수: CAS_D = 40

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| CAS_V | -W_PRF/2, 0, 0 | W_PRF, CAS_D, L_PRF |  |

## T_CAS_H

외장 가로 프로파일. 원점 = 왼쪽 끝 높이 중심, 패널 안쪽 면 (몸체는 안쪽 +Y)

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_PRF | 1000 | mm |
| W_PRF | 40 | mm |

형상 고정 치수: CAS_D = 40

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| CAS_H | 0, 0, -W_PRF/2 | L_PRF, CAS_D, W_PRF |  |

## T_COVER_COL

기둥 선 커버. 원점 = 커버 중심선 하단, 패널 안쪽 면

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| H_CVR | 3600 | mm |
| W_CVR | 80 | mm |

형상 고정 치수: PANEL_T = 20, CVR_T = 15

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| COVER | -W_CVR/2, -PANEL_T-CVR_T, 0 | W_CVR, CVR_T, H_CVR |  |

## T_COVER_CORNER

모서리 커버. 로컬 +X, +Y 사분면이 안쪽

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| H_CVR | 4500 | mm |

형상 고정 치수: PANEL_T = 20, CNR_L = 100, CNR_T = 15

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| LEG_X | -PANEL_T-CNR_T, -PANEL_T-CNR_T, 0 | CNR_L+PANEL_T+CNR_T, CNR_T, H_CVR |  |
| LEG_Y | -PANEL_T-CNR_T, -PANEL_T-CNR_T, 0 | CNR_T, CNR_L+PANEL_T+CNR_T, H_CVR |  |

## T_COVER_SKIRT

하부 스커트. 원점 = 좌하단, 패널 안쪽 면

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_CVR | 5000 | mm |
| H_CVR | 100 | mm |

형상 고정 치수: PANEL_T = 20, CVR_T = 15

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| COVER | 0, -PANEL_T-CVR_T, 0 | L_CVR, CVR_T, H_CVR |  |

## T_COVER_TRIM

상부 트림. 원점 = 트림 좌하단, 패널 안쪽 면

| 입력 Expression | 기본값 | 종류 |
| --- | --- | --- |
| L_CVR | 5000 | mm |
| H_CVR | 100 | mm |

형상 고정 치수: PANEL_T = 20, CVR_T = 15

| 형상 | 원점 (X, Y, Z) | 길이 (X, Y, Z) | |
| --- | --- | --- | --- |
| COVER | 0, -PANEL_T-CVR_T, 0 | L_CVR, CVR_T, H_CVR |  |
