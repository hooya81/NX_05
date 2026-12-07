using System.Drawing;
using StockerGen.Core.Model;

namespace StockerGen.UI
{
    /// <summary>셀 코드별 표시 색과 이름. 셀 배치 표와 평면 미리보기가 같은 색을 쓴다.</summary>
    internal static class Palette
    {
        public static Color get_color(CellCode c) => c switch
        {
            CellCode.P => Color.FromArgb(198, 224, 180),  // 연두: 퍼지
            CellCode.IO => Color.FromArgb(255, 192, 128), // 주황: 입출고
            CellCode.E => Color.FromArgb(217, 217, 217),  // 회색: 빈 칸
            _ => Color.FromArgb(221, 235, 247)            // 하늘: 보관
        };

        public static string get_name(CellCode c) => c switch
        {
            CellCode.P => "퍼지",
            CellCode.IO => "입출고",
            CellCode.E => "빈 칸",
            _ => "보관"
        };

        public static readonly Color Aisle = Color.FromArgb(255, 242, 204);
        public static readonly Color EndZone = Color.FromArgb(234, 234, 244);
        public static readonly Color Opening = Color.FromArgb(220, 60, 60);
        public static readonly Color Door = Color.FromArgb(40, 90, 200);
    }
}
