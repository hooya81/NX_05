using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace StockerGen.Core.Layout
{
    /// <summary>템플릿 파트 파일 이름(확장자 제외). 템플릿 폴더에 같은 이름의 .prt가 있어야 한다.</summary>
    public static class Templates
    {
        public const string Assy = "STK_ASSY";       // 빈 어셈블리 (TOP, 서브 ASY 공용)
        public const string Layout = "STK_LAYOUT";   // 레이아웃 파트 (상위 변수 + 셀 CSYS)

        public const string Column = "T_COLUMN";
        public const string Beam = "T_BEAM";
        public const string CellStore = "T_CELL_STORE";
        public const string CellPurge = "T_CELL_PURGE";
        public const string CellPort = "T_CELL_PORT";
        public const string CellEmpty = "T_CELL_EMPTY";
        public const string Rail = "T_RAIL";
        public const string Mast = "T_MAST";
        public const string CraneFix = "T_CRANE_FIX";
        public const string PanelSide = "T_PANEL_SIDE";
        public const string PanelOpen = "T_PANEL_OPEN";
        public const string Door = "T_DOOR";
        public const string TopCover = "T_TOP_COVER";
        public const string CabSide = "T_CAB_SIDE";         // 좌·우 끝 구간 붙박이장
        public const string CabBottom = "T_CAB_BOTTOM";     // 1단 아래 붙박이장
        public const string CabTop = "T_CAB_TOP";           // 최상단 위 붙박이장
        public const string CasV = "T_CAS_V";               // 외장 세로 프로파일
        public const string CasH = "T_CAS_H";               // 외장 가로 프로파일
        public const string CoverCol = "T_COVER_COL";       // 측면 기둥 선 세로 커버
        public const string CoverCorner = "T_COVER_CORNER"; // 모서리 세로 커버
        public const string CoverSkirt = "T_COVER_SKIRT";   // 하부 스커트
        public const string CoverTrim = "T_COVER_TRIM";     // 상부 트림

        public static readonly string[] All =
        {
            Assy, Layout, Column, Beam, CellStore, CellPurge, CellPort, CellEmpty,
            Rail, Mast, CraneFix, PanelSide, PanelOpen, Door, TopCover,
            CabSide, CabBottom, CabTop, CasV, CasH,
            CoverCol, CoverCorner, CoverSkirt, CoverTrim
        };
    }

    /// <summary>서브 어셈블리 그룹. NX에서 각각 별도 ASY 파트가 된다.</summary>
    public enum Group { RACK_L, RACK_R, CRANE, CABINET, CASING }

    /// <summary>
    /// 템플릿 + 템플릿 Expression 값. 같은 Variant는 파트 파일 하나를 공유한다.
    /// </summary>
    public sealed class Variant : IEquatable<Variant>
    {
        public string Template { get; }
        public IReadOnlyDictionary<string, string> Params { get; }
        public string Key { get; }

        public Variant(string template, IDictionary<string, object> parameters = null)
        {
            Template = template;
            var dict = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (parameters != null)
                foreach (var kv in parameters)
                    dict[kv.Key] = get_text(kv.Value);
            Params = dict;
            Key = template + "|" + string.Join(";", dict.Select(kv => kv.Key + "=" + kv.Value));
        }

        /// <summary>숫자는 소수 3자리까지, 문자열은 그대로. NX Expression RHS로 바로 쓸 수 있는 형식.</summary>
        private static string get_text(object v) => v switch
        {
            double d => d.ToString("0.###", CultureInfo.InvariantCulture),
            float f => f.ToString("0.###", CultureInfo.InvariantCulture),
            int i => i.ToString(CultureInfo.InvariantCulture),
            _ => v?.ToString() ?? ""
        };

        public bool Equals(Variant other) => other != null && Key == other.Key;
        public override bool Equals(object obj) => Equals(obj as Variant);
        public override int GetHashCode() => Key.GetHashCode();
        public override string ToString() => Key;
    }

    /// <summary>컴포넌트 하나의 배치. 템플릿 원점(CSYS_ORIGIN)을 Origin/Orientation에 맞춘다.</summary>
    public class Placement
    {
        public Group Group;
        public string Name;        // NX 컴포넌트 이름
        public Variant Variant;
        public Vec3 Origin;
        public Rot Orientation;
    }

    /// <summary>레이아웃 파트에 만들 기준 CSYS.</summary>
    public class Frame
    {
        public string Name;
        public Vec3 Origin;
        public Rot Orientation;
    }

    public class LayoutResult
    {
        public List<Placement> Placements = new List<Placement>();
        public List<Frame> Frames = new List<Frame>();

        /// <summary>레이아웃 파트에 쓸 상위 변수 (이름 → 값, 단위 mm이면 true).</summary>
        public List<(string Name, string Value, bool IsLength, bool IsString)> LayoutExpressions =
            new List<(string, string, bool, bool)>();

        /// <summary>면별 외장 컷팅 영역 (미리보기용).</summary>
        public List<(Model.Side Face, Rect2 Cut)> Cuts = new List<(Model.Side, Rect2)>();

        public IEnumerable<Variant> DistinctVariants =>
            Placements.Select(p => p.Variant).Distinct();
    }
}
