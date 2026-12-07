using System;
using System.Collections.Generic;
using System.Linq;

namespace StockerGen.Core.Model
{
    /// <summary>프로파일 종류: 기둥 또는 가로 빔.</summary>
    public enum ProfileKind { COL, BEAM }

    /// <summary>
    /// 프로파일 하나 (PROFILE.csv 한 줄). 단면 형상은 템플릿 파트(TEMPLATE.prt)에 직접 모델링하고,
    /// 프로그램은 길이(L_COL / L_BEAM)만 바꾼다. 크기는 다른 부품 위치 계산에 쓴다.
    ///   기둥: W = 열 방향(X) 폭, D = 깊이 방향(Y) 폭.  원점 = 단면 중심
    ///   빔:   D = 깊이 방향(Y) 폭, H = 단면 높이(Z).   원점 = 빔 끝, 윗면이 단 바닥 높이
    /// </summary>
    public class ProfileSpec
    {
        public string Name;
        public ProfileKind Kind;
        public string Template;
        public double W, D, H;
        public int SourceLine;
    }

    /// <summary>프로파일을 지정하는 위치.</summary>
    public enum ProfilePos
    {
        COL_F,       // 기둥 앞 (통로 쪽)
        COL_B,       // 기둥 뒤 (외장 쪽)
        COL_END,     // 양 끝 열 선 기둥 (앞·뒤 모두). 비우면 앞/뒤 설정
        BEAM_F,      // 빔 앞
        BEAM_B,      // 빔 뒤
        BEAM_BOTTOM, // 최하단(1단 바닥) 빔. 비우면 앞/뒤 설정
        BEAM_TOP     // 최상단 위 빔. 비우면 앞/뒤 설정
    }

    public static class ProfileDefaults
    {
        public const string Col = "COL_STD";
        public const string Beam = "BEAM_STD";

        /// <summary>PROFILE.csv가 없을 때 쓰는 기본 프로파일 (템플릿 생성 도구가 만드는 T_COLUMN / T_BEAM).</summary>
        public static List<ProfileSpec> make_defaults() => new List<ProfileSpec>
        {
            new ProfileSpec { Name = Col, Kind = ProfileKind.COL, Template = "T_COLUMN", W = 60, D = 60 },
            new ProfileSpec { Name = Beam, Kind = ProfileKind.BEAM, Template = "T_BEAM", D = 40, H = 40 },
        };

        public static string get_label(ProfilePos p) => p switch
        {
            ProfilePos.COL_F => "기둥 앞 (통로 쪽)",
            ProfilePos.COL_B => "기둥 뒤 (외장 쪽)",
            ProfilePos.COL_END => "양 끝 기둥 (비우면 앞/뒤)",
            ProfilePos.BEAM_F => "빔 앞",
            ProfilePos.BEAM_B => "빔 뒤",
            ProfilePos.BEAM_BOTTOM => "최하단 빔 (비우면 앞/뒤)",
            _ => "최상단 빔 (비우면 앞/뒤)"
        };

        public static ProfileKind get_kind(ProfilePos p) => p <= ProfilePos.COL_END ? ProfileKind.COL : ProfileKind.BEAM;

        /// <summary>GLOBAL.csv 키 이름. 예: PRF_L_COL_F</summary>
        public static string get_key(Side side, ProfilePos p) => $"PRF_{side}_{p}";
    }
}
