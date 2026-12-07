using System;
using System.Collections.Generic;
using System.Linq;

namespace StockerGen.Core.Model
{
    /// <summary>랙 배치: 좌측만, 우측만, 양쪽.</summary>
    public enum RackSides { L, R, LR }

    /// <summary>붙박이장 위치 (면 기준, 좌 = 1열 쪽).</summary>
    public enum CabPos { Left, Right, Bottom, Top }

    /// <summary>랙 한쪽.</summary>
    public enum Side { L, R }

    /// <summary>CELL_MAP 셀 코드.</summary>
    public enum CellCode
    {
        S,   // 보관 선반
        P,   // 퍼지 선반
        IO,  // 입출고 포트
        E    // 빈 칸 / 보강
    }

    /// <summary>CASING 시트의 면.</summary>
    public enum CasingFace { L, R, END_L, END_R, TOP }

    /// <summary>CASING 시트의 유형.</summary>
    public enum CasingType { OPEN, DOOR, COVER, NONE }

    /// <summary>GLOBAL 시트 값. 단위는 mm.</summary>
    public class GlobalParams
    {
        public int N_COL = 10;
        public int N_TIER = 8;
        public double P_COL = 500;
        public double P_TIER = 450;
        public double W_AISLE = 900;
        public double D_RACK = 600;
        public double H_BASE = 400;
        public double H_TOP = 500;
        public double L_END_L = 1200;
        public double L_END_R = 1200;
        public RackSides RACK_SIDES = RackSides.LR;
        // ---- 프로파일 지정 (PROFILE.csv의 NAME). 비우면 기본값/앞·뒤 설정 ----
        public string PRF_L_COL_F = "", PRF_L_COL_B = "", PRF_L_COL_END = "";
        public string PRF_L_BEAM_F = "", PRF_L_BEAM_B = "", PRF_L_BEAM_BOTTOM = "", PRF_L_BEAM_TOP = "";
        public string PRF_R_COL_F = "", PRF_R_COL_B = "", PRF_R_COL_END = "";
        public string PRF_R_BEAM_F = "", PRF_R_BEAM_B = "", PRF_R_BEAM_BOTTOM = "", PRF_R_BEAM_TOP = "";
        public string PORT_TYPE = "OHT";

        /// <summary>외장 개구부 테두리 여유.</summary>
        public double OPEN_MARGIN = 20;

        // ---- 여유 공간 붙박이장 (L면·R면 공통) ----
        // 좌(1열 쪽 끝 구간)·우(마지막 열 쪽 끝 구간)는 전체 높이, 하부 = 1단 아래(H_BASE), 상부 = 최상단 위(H_TOP).
        // 붙박이장이 먼저 자리를 차지하고, 패널·커버류는 그 사이 영역에만 만든다.
        public bool CAB_LEFT = true, CAB_RIGHT = true, CAB_BOTTOM = true, CAB_TOP = true;

        // ---- 외장 프레임 커버 (면별) ----
        /// <summary>측면 기둥 선마다 세로 커버 (패널 이음부/기둥을 덮음)</summary>
        public bool COVER_COL_L = true, COVER_COL_R = true;
        public double W_COVER_COL_L = 80, W_COVER_COL_R = 80;
        /// <summary>하부 스커트(걸레받이)</summary>
        public bool COVER_SKIRT_L = true, COVER_SKIRT_R = true, COVER_SKIRT_END = true;
        public double H_SKIRT_L = 100, H_SKIRT_R = 100, H_SKIRT_END = 100;
        /// <summary>상부 트림(몰딩)</summary>
        public bool COVER_TRIM_L = true, COVER_TRIM_R = true, COVER_TRIM_END = true;
        public double H_TRIM_L = 80, H_TRIM_R = 80, H_TRIM_END = 80;
        /// <summary>네 모서리 세로 커버 (두 면이 만나는 곳이라 공통)</summary>
        public bool COVER_CORNER = true;

        // ---- 외장 프로파일 (면별 열·단 균등 분할) ----
        // 붙박이장 사이 영역을 외장 열 수 x 단 수로 나눠 세로·가로 프로파일을 놓고, 칸마다 패널 한 장.
        // 열 수 0 = 사용 안 함 (랙 열 단위 패널). 프로파일 폭은 두 면 공통.
        public int CAS_COL_L = 0, CAS_TIER_L = 0, CAS_COL_R = 0, CAS_TIER_R = 0;
        public double W_CAS_V = 40;   // 세로 프로파일 폭 (가로 방향 치수)
        public double W_CAS_H = 40;   // 가로 프로파일 높이 (세로 방향 치수)

        public int get_cas_col(Side f) => f == Side.L ? CAS_COL_L : CAS_COL_R;     // 외장 열 수
        public int get_cas_tier(Side f) => f == Side.L ? CAS_TIER_L : CAS_TIER_R;  // 외장 단 수
        public bool chk_cas_grid(Side f) => get_cas_col(f) > 0;                    // 외장 프로파일 사용 여부

        // ---- 셀 종류별 외장 컷팅 ----
        // 켜진 셀 종류는 그 셀 앞(랙 바깥면) 외장에 컷팅 영역을 만든다. 오프셋도 따라간다.
        // 폭·높이 0 = 자동(셀 피치 - 2 x OPEN_MARGIN, 셀 가운데). 높이를 지정하면 CUT_Z_* = 셀 아래끝에서 컷팅 아래끝까지.
        // 컷팅 영역에 걸리는 패널은 개구부 패널로, 기둥 선 커버·스커트·트림은 조각으로 나뉜다.
        public bool CUT_S = false, CUT_P = false, CUT_IO = true;
        /// <summary>커버를 자르고 남은 조각이 이보다 짧으면 만들지 않는다 (mm).</summary>
        public double MIN_COVER_PIECE = 50;
        public double CUT_W_S = 0, CUT_H_S = 0, CUT_Z_S = 0;
        public double CUT_W_P = 0, CUT_H_P = 0, CUT_Z_P = 0;
        public double CUT_W_IO = 0, CUT_H_IO = 0, CUT_Z_IO = 0;

        public bool chk_cut_on(CellCode c) => c switch { CellCode.S => CUT_S, CellCode.P => CUT_P, CellCode.IO => CUT_IO, _ => false };
        public double get_cut_w(CellCode c) => c switch { CellCode.S => CUT_W_S, CellCode.P => CUT_W_P, CellCode.IO => CUT_W_IO, _ => 0 };
        public double get_cut_h(CellCode c) => c switch { CellCode.S => CUT_H_S, CellCode.P => CUT_H_P, CellCode.IO => CUT_H_IO, _ => 0 };
        public double get_cut_z(CellCode c) => c switch { CellCode.S => CUT_Z_S, CellCode.P => CUT_Z_P, CellCode.IO => CUT_Z_IO, _ => 0 };

        /// <summary>검증용 최소 피치. 0이면 검사하지 않는다.</summary>
        public double MIN_P_COL = 0;
        public double MIN_P_TIER = 0;

        // ---- 파생 치수 ----
        public double RackHeight => H_BASE + N_TIER * P_TIER + H_TOP;
        public double RackLength => N_COL * P_COL;
        public double XMin => -L_END_L;
        public double XMax => RackLength + L_END_R;
        public double TotalLength => XMax - XMin;
        public bool HasLeft => RACK_SIDES == RackSides.L || RACK_SIDES == RackSides.LR;
        public bool HasRight => RACK_SIDES == RackSides.R || RACK_SIDES == RackSides.LR;
        /// <summary>
        /// 뒤 기둥이 랙 뒷면 밖으로 튀어나온 만큼 외장 면을 바깥으로 민다 (프로파일 D / 2).
        /// StockerConfig.ResolveProfiles()가 채운다. CSV에 저장하지 않는 계산값이라 속성으로 둔다.
        /// </summary>
        public double CasingGapL { get; set; }
        public double CasingGapR { get; set; }

        public double YMin => HasLeft ? -(W_AISLE / 2 + D_RACK + CasingGapL) : -W_AISLE / 2;
        public double YMax => HasRight ? (W_AISLE / 2 + D_RACK + CasingGapR) : W_AISLE / 2;
        public double TotalWidth => YMax - YMin;

        public double RackTopZ => H_BASE + N_TIER * P_TIER;

        // ---- 면별 외장 값 ----
        // 붙박이장은 두 면 공통 (face는 호출부 호환용으로만 받음)
        public bool chk_cab_on(Side face, CabPos pos) =>
            pos switch { CabPos.Left => CAB_LEFT, CabPos.Right => CAB_RIGHT, CabPos.Bottom => CAB_BOTTOM, _ => CAB_TOP };

        /// <summary>켜져 있고 여유가 0보다 클 때만 붙박이장을 만든다.</summary>
        public bool chk_has_cab(Side face, CabPos pos) => chk_cab_on(face, pos) && pos switch
        {
            CabPos.Left => L_END_L > 0,
            CabPos.Right => L_END_R > 0,
            CabPos.Bottom => H_BASE > 0,
            _ => H_TOP > 0
        };

        /// <summary>면에서 붙박이장 사이에 남는 영역 = 패널·커버류가 들어가는 곳.</summary>
        public double get_mid_x0(Side f) => chk_has_cab(f, CabPos.Left) ? 0 : XMin;
        public double get_mid_x1(Side f) => chk_has_cab(f, CabPos.Right) ? RackLength : XMax;
        public double get_mid_z0(Side f) => chk_has_cab(f, CabPos.Bottom) ? H_BASE : 0;
        public double get_mid_z1(Side f) => chk_has_cab(f, CabPos.Top) ? RackTopZ : RackHeight;
        public double get_mid_h(Side f) => get_mid_z1(f) - get_mid_z0(f);

        public bool chk_cover_col(Side f) => f == Side.L ? COVER_COL_L : COVER_COL_R;
        public double get_w_cover_col(Side f) => f == Side.L ? W_COVER_COL_L : W_COVER_COL_R;
        public bool chk_skirt(Side f) => f == Side.L ? COVER_SKIRT_L : COVER_SKIRT_R;
        public double get_h_skirt(Side f) => f == Side.L ? H_SKIRT_L : H_SKIRT_R;
        public bool chk_trim(Side f) => f == Side.L ? COVER_TRIM_L : COVER_TRIM_R;
        public double get_h_trim(Side f) => f == Side.L ? H_TRIM_L : H_TRIM_R;

        /// <summary>CSV에 있었지만 위 필드에 없는 값. 템플릿 Expression에 그대로 넘길 수 있다.</summary>
        public Dictionary<string, string> Extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>CASING 시트 한 줄.</summary>
    public class CasingRule
    {
        public CasingFace Face;
        public int? ColFrom, ColTo, TierFrom, TierTo;
        public CasingType Type;
        public int SourceLine;
    }

    /// <summary>
    /// 셀 위치 오프셋 (mm). 격자 위치에서 전역 X(열 번호가 커지는 방향), Z(위)로 옮긴다.
    /// 셀이 단 경계에 걸리면 그 사이 가로 빔은 만들지 않는다. 기둥은 그대로 둔다.
    /// </summary>
    public class CellOffset
    {
        public Side Side;
        public int Tier, Col;
        public double DX, DZ;
        public int SourceLine;
    }

    /// <summary>조건표 전체.</summary>
    public class StockerConfig
    {
        public GlobalParams Global = new GlobalParams();

        /// <summary>[side][tier-1, col-1] 셀 코드. 시트에 없는 칸은 S.</summary>
        public Dictionary<Side, CellCode[,]> CellMap = new Dictionary<Side, CellCode[,]>();

        public List<CasingRule> Casing = new List<CasingRule>();

        /// <summary>오프셋이 있는 셀만 들어 있다.</summary>
        public List<CellOffset> Offsets = new List<CellOffset>();

        /// <summary>프로파일 목록 (PROFILE.csv). 비어 있으면 기본 프로파일을 쓴다.</summary>
        public List<ProfileSpec> Profiles = ProfileDefaults.make_defaults();

        public ProfileSpec get_profile(string name) =>
            Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>위치에 지정된 프로파일 이름 (GLOBAL의 PRF_* 값, 공백이면 "").</summary>
        public string get_assigned_name(Side side, ProfilePos pos) =>
            (typeof(GlobalParams).GetField(ProfileDefaults.get_key(side, pos))?.GetValue(Global) as string ?? "").Trim();

        public void set_profile(Side side, ProfilePos pos, string name) =>
            typeof(GlobalParams).GetField(ProfileDefaults.get_key(side, pos))?.SetValue(Global, name ?? "");

        /// <summary>그 위치의 앞/뒤 기본 → 종류의 첫 프로파일 순으로 찾는다. 못 찾으면 null.</summary>
        private ProfileSpec get_resolved_profile(Side side, ProfilePos specific, ProfilePos general, ProfileKind kind)
        {
            foreach (var pos in new[] { specific, general })
            {
                var n = get_assigned_name(side, pos);
                if (n.Length == 0) continue;
                var p = get_profile(n);
                if (p != null && p.Kind == kind) return p;
            }
            return Profiles.FirstOrDefault(p => p.Kind == kind);
        }

        /// <summary>열 선 line(0..N_COL)의 앞/뒤 기둥 프로파일.</summary>
        public ProfileSpec get_column_profile(Side side, int line, bool front)
        {
            var general = front ? ProfilePos.COL_F : ProfilePos.COL_B;
            bool end = line == 0 || line == Global.N_COL;
            return get_resolved_profile(side, end ? ProfilePos.COL_END : general, general, ProfileKind.COL);
        }

        /// <summary>빔 단 level(1..N_TIER+1)의 앞/뒤 빔 프로파일.</summary>
        public ProfileSpec get_beam_profile(Side side, int level, bool front)
        {
            var general = front ? ProfilePos.BEAM_F : ProfilePos.BEAM_B;
            var specific = level == 1 ? ProfilePos.BEAM_BOTTOM : level == Global.N_TIER + 1 ? ProfilePos.BEAM_TOP : general;
            return get_resolved_profile(side, specific, general, ProfileKind.BEAM);
        }

        /// <summary>열 선 line 기둥 폭(X). 앞·뒤 중 큰 값.</summary>
        public double get_column_w(Side side, int line) =>
            Math.Max(get_column_profile(side, line, true)?.W ?? 0, get_column_profile(side, line, false)?.W ?? 0);

        /// <summary>앞(front) 또는 뒤 기둥의 최대 깊이(Y).</summary>
        public double get_max_column_d(Side side, bool front) =>
            Enumerable.Range(0, Math.Max(Global.N_COL, 0) + 1).Select(i => get_column_profile(side, i, front)?.D ?? 0).DefaultIfEmpty(0).Max();

        /// <summary>남는 크레인 통로 폭 = 통로 폭 - 양쪽 앞 기둥이 튀어나온 만큼.</summary>
        public double ClearAisle =>
            Global.W_AISLE - (Global.HasLeft ? get_max_column_d(Side.L, true) / 2 : 0) - (Global.HasRight ? get_max_column_d(Side.R, true) / 2 : 0);

        /// <summary>외장 간격(뒤 기둥 돌출)을 계산해 GlobalParams에 넣는다. 배치 계산·미리보기 전에 부른다.</summary>
        public void refresh_profiles()
        {
            if (Profiles == null || Profiles.Count == 0) Profiles = ProfileDefaults.make_defaults();
            Global.CasingGapL = Global.HasLeft ? get_max_column_d(Side.L, false) / 2 : 0;
            Global.CasingGapR = Global.HasRight ? get_max_column_d(Side.R, false) / 2 : 0;
        }

        public CellOffset get_offset(Side side, int tier, int col) =>
            Offsets.LastOrDefault(o => o.Side == side && o.Tier == tier && o.Col == col);

        /// <summary>오프셋을 지정한다. 0, 0이면 지운다.</summary>
        public void set_offset(Side side, int tier, int col, double dx, double dz)
        {
            Offsets.RemoveAll(o => o.Side == side && o.Tier == tier && o.Col == col);
            if (Math.Abs(dx) > 1e-9 || Math.Abs(dz) > 1e-9)
                Offsets.Add(new CellOffset { Side = side, Tier = tier, Col = col, DX = dx, DZ = dz });
        }

        public CellCode get_cell(Side side, int tier, int col)
        {
            if (CellMap.TryGetValue(side, out var map)
                && tier - 1 < map.GetLength(0) && col - 1 < map.GetLength(1))
                return map[tier - 1, col - 1];
            return CellCode.S;
        }

        /// <summary>
        /// N_TIER x N_COL 크기로 양쪽 셀 맵을 맞춘다. 겹치는 칸의 값은 유지하고 새 칸은 S.
        /// 입력 화면에서 열/단 수를 바꿀 때 쓴다.
        /// </summary>
        public void set_cell_map_size()
        {
            int tiers = Math.Max(Global.N_TIER, 0);
            int cols = Math.Max(Global.N_COL, 0);
            foreach (Side side in Enum.GetValues(typeof(Side)))
            {
                var next = new CellCode[tiers, cols];
                if (CellMap.TryGetValue(side, out var old))
                {
                    int t = Math.Min(tiers, old.GetLength(0));
                    int c = Math.Min(cols, old.GetLength(1));
                    for (int i = 0; i < t; i++)
                    for (int j = 0; j < c; j++)
                        next[i, j] = old[i, j];
                }
                CellMap[side] = next;
            }
            Offsets.RemoveAll(o => o.Tier < 1 || o.Tier > tiers || o.Col < 1 || o.Col > cols);
        }

        /// <summary>샘플과 같은 기본값 + 좌측 끝면 도어.</summary>
        public static StockerConfig make_default()
        {
            var cfg = new StockerConfig();
            cfg.set_cell_map_size();
            cfg.Casing.Add(new CasingRule { Face = CasingFace.END_L, Type = CasingType.DOOR });
            return cfg;
        }
    }
}
