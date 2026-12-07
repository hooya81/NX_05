using System;
using System.Globalization;

namespace StockerGen.Core.Layout
{
    public struct Vec3
    {
        public double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", X, Y, Z);
    }

    /// <summary>
    /// 회전 행렬. 행 = 부품 로컬 축(X, Y, Z)을 전역 좌표로 표현한 것.
    /// NX Matrix3x3(Xx..Zz)와 같은 규약이다.
    /// </summary>
    public struct Rot
    {
        public double Xx, Xy, Xz, Yx, Yy, Yz, Zx, Zy, Zz;

        public static readonly Rot Identity = new Rot { Xx = 1, Yy = 1, Zz = 1 };

        /// <summary>Z축 기준 180° (우측 랙: 로컬 Y가 -Y 통로 쪽).</summary>
        public static readonly Rot RotZ180 = new Rot { Xx = -1, Yy = -1, Zz = 1 };

        /// <summary>Z축 기준 +90° (로컬 X → 전역 +Y, 로컬 Y → 전역 -X).</summary>
        public static readonly Rot RotZ90 = new Rot { Xy = 1, Yx = -1, Zz = 1 };

        /// <summary>Z축 기준 -90° (로컬 X → 전역 -Y, 로컬 Y → 전역 +X).</summary>
        public static readonly Rot RotZm90 = new Rot { Xy = -1, Yx = 1, Zz = 1 };

        /// <summary>X축 기준 180° (상부 레일처럼 위에서 아래로 매다는 부품).</summary>
        public static readonly Rot RotX180 = new Rot { Xx = 1, Yy = -1, Zz = -1 };

        public string Name =>
            Equals(Identity) ? "I" :
            Equals(RotZ180) ? "Z180" :
            Equals(RotZ90) ? "Z90" :
            Equals(RotZm90) ? "Z-90" :
            Equals(RotX180) ? "X180" : "CUSTOM";

        public bool Equals(Rot o) =>
            Math.Abs(Xx - o.Xx) < 1e-9 && Math.Abs(Xy - o.Xy) < 1e-9 && Math.Abs(Xz - o.Xz) < 1e-9 &&
            Math.Abs(Yx - o.Yx) < 1e-9 && Math.Abs(Yy - o.Yy) < 1e-9 && Math.Abs(Yz - o.Yz) < 1e-9 &&
            Math.Abs(Zx - o.Zx) < 1e-9 && Math.Abs(Zy - o.Zy) < 1e-9 && Math.Abs(Zz - o.Zz) < 1e-9;
    }
}
