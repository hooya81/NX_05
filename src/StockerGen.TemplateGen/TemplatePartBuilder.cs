using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NXOpen;
using NXOpen.Features;
using NXOpen.GeometricUtilities;
using StockerGen.Core.Layout;

namespace StockerGen.TemplateGen
{
    /// <summary>
    /// TemplateSpec 하나를 NX 파트로 만든다.
    ///   1) 새 파트 (mm)
    ///   2) Expression: Inputs(프로그램이 바꾸는 값) + Internal(형상 고정 치수)
    ///   3) 블록 형상: 길이는 Expression 식, 원점이 식이면 Expression 기반 점으로 연결(연관)
    ///   4) CSYS_ORIGIN 좌표계, MODEL 참조 세트
    /// NX Open 호출은 이 파일에만 있다. NX 버전에 따라 API가 다르면 이 파일만 고치면 된다.
    /// </summary>
    public class TemplatePartBuilder
    {
        private readonly Session _s;
        private readonly Action<string> _warn;
        private bool _originWarned;
        private int _seq;
        private string _box = "";   // 지금 만드는 형상 이름 (오류 메시지용)
        public string CurrentStep => _box;

        public TemplatePartBuilder(Session s, Action<string> warn)
        {
            _s = s;
            _warn = warn;
        }

        public void make_part(TemplateSpec spec, string path)
        {
            Part part = make_new_part(path);
            _seq = 0;
            _box = "Expression";
            Unit mm = part.UnitCollection.FindObject("MilliMeter");

            // Expression
            foreach (var e in spec.AllExpressions)
            {
                switch (e.Kind)
                {
                    case ExprKind.String:
                        part.Expressions.CreateExpression("String", $"{e.Name}=\"{e.Default}\"");
                        break;
                    case ExprKind.Number:
                        part.Expressions.CreateExpression("Number", $"{e.Name}={e.Default}");
                        break;
                    default:
                        part.Expressions.CreateWithUnits($"{e.Name}={e.Default}", mm);
                        break;
                }
            }

            // 블록 형상
            var bodies = new List<Body>();
            Body main = null;
            foreach (var box in spec.Boxes)
            {
                _box = box.Name;  // 실패 시 메시지에 형상 이름을 붙이기 위해
                if (box.Subtract)
                {
                    if (main == null) { _warn($"{spec.Name}/{box.Name}: 뺄 본체가 없어 건너뜁니다."); continue; }
                    make_block(part, mm, box, main);
                }
                else
                {
                    var body = make_block(part, mm, box, null);
                    if (body != null)
                    {
                        bodies.Add(body);
                        main ??= body;
                    }
                }
            }

            // 조립 기준 좌표계 (절대 원점). 배치 프로그램은 파트의 절대 원점을 기준으로 놓는다
            NXMatrix identity = part.NXMatrices.Create(new Matrix3x3 { Xx = 1, Yy = 1, Zz = 1 });
            part.CoordinateSystems.CreateCoordinateSystem(new Point3d(0, 0, 0), identity, false).SetName("CSYS_ORIGIN");

            add_to_model_ref_set(part, bodies, spec.Name);

            PartSaveStatus st = part.Save(BasePart.SaveComponents.False, BasePart.CloseAfterSave.True);
            st?.Dispose();
        }

        // ------------------------------------------------------------------

        /// <summary>
        /// 새 모델 파트. 표준 mm 모델 템플릿으로 만들고, 없으면 빈 템플릿으로 다시 시도한다.
        /// </summary>
        private Part make_new_part(string path)
        {
            if (File.Exists(path)) File.Delete(path);
            try
            {
                return make_new_part_from_template(path, useBlank: false);
            }
            catch (NXException ex)
            {
                _warn($"표준 모델 템플릿으로 새 파트를 만들지 못해 빈 템플릿으로 만듭니다 ({ex.Message}).");
                return make_new_part_from_template(path, useBlank: true);
            }
        }

        private Part make_new_part_from_template(string path, bool useBlank)
        {
            FileNew fn = _s.Parts.FileNew();
            try
            {
                if (useBlank)
                {
                    fn.UseBlankTemplate = true;
                    fn.ApplicationName = "GatewayTemplate";
                }
                else
                {
                    fn.TemplateFileName = "model-plain-1-mm-template.prt";
                    fn.UseBlankTemplate = false;
                    fn.ApplicationName = "ModelTemplate";
                    fn.TemplateType = FileNewTemplateType.Item;
                }
                fn.Units = Part.Units.Millimeters;
                fn.NewFileName = path;
                fn.MasterFileName = "";
                fn.MakeDisplayedPart = true;
                fn.Commit();
            }
            finally
            {
                fn.Destroy();
            }
            return _s.Parts.Work;
        }

        /// <summary>
        /// 블록 하나. target이 있으면 target에서 빼고(개구부) target을 돌려준다.
        /// </summary>
        private Body make_block(Part part, Unit mm, BoxSpec box, Body target)
        {
            // 원점 좌표 Expression (상수면 Expression 없이 숫자로)
            Expression ex = make_origin_expr(part, mm, box.X), ey = make_origin_expr(part, mm, box.Y), ez = make_origin_expr(part, mm, box.Z);
            double x = ex?.Value ?? get_num(box.X), y = ey?.Value ?? get_num(box.Y), z = ez?.Value ?? get_num(box.Z);

            BlockFeatureBuilder b = part.Features.CreateBlockFeatureBuilder(null);
            try
            {
                b.Type = BlockFeatureBuilder.Types.OriginAndEdgeLengths;
                b.SetOriginAndLengths(new Point3d(x, y, z), box.LX, box.LY, box.LZ);

                // 원점이 Expression 식이면 Expression 기반 점으로 바꿔 값이 바뀔 때 따라오게 한다
                if (ex != null || ey != null || ez != null)
                    set_associative_origin(part, mm, b, ex, ey, ez, x, y, z, box);

                if (target != null)
                {
                    b.BooleanOption.Type = BooleanOperation.BooleanType.Subtract;
                    b.BooleanOption.SetTargetBodies(new[] { target });
                }
                else
                {
                    b.BooleanOption.Type = BooleanOperation.BooleanType.Create;
                }

                Feature f = b.CommitFeature();
                f.SetName(box.Name);
                if (target != null) return target;
                Body[] bodies = ((BodyFeature)f).GetBodies();
                return bodies.Length > 0 ? bodies[0] : null;
            }
            finally
            {
                b.Destroy();
            }
        }

        /// <summary>
        /// 식이 숫자 상수면 null, 아니면 "ORG_{n}=식" Expression을 만든다.
        /// NX Expression 이름은 영문자로 시작해야 한다 (밑줄로 시작하면 "expression variable does not exist" 오류).
        /// </summary>
        private Expression make_origin_expr(Part part, Unit mm, string formula)
        {
            if (double.TryParse(formula, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) return null;
            return part.Expressions.CreateWithUnits($"ORG_{++_seq}={formula}", mm);
        }

        private static double get_num(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>
        /// BlockFeatureBuilder.OriginPoint 에 Expression 기반 점을 넣는다.
        /// NX 버전에 따라 이 속성이 없을 수 있어 리플렉션으로 찾는다. 없으면 원점은 고정값으로 남고 한 번 경고한다.
        /// </summary>
        private void set_associative_origin(Part part, Unit mm, BlockFeatureBuilder b,
                                          Expression ex, Expression ey, Expression ez,
                                          double x, double y, double z, BoxSpec box)
        {
            var prop = b.GetType().GetProperty("OriginPoint");
            if (prop == null || !prop.CanWrite)
            {
                if (!_originWarned)
                    _warn("이 NX 버전에는 BlockFeatureBuilder.OriginPoint가 없어 블록 원점이 Expression과 연결되지 않습니다. " +
                          "OPEN_X/OPEN_Z 등 원점 식이 있는 템플릿은 NX에서 블록 원점을 직접 Expression으로 연결해 주세요.");
                _originWarned = true;
                return;
            }

            Scalar make_scalar(Expression e, double v) => e != null
                ? part.Scalars.CreateScalarExpression(e, Scalar.DimensionalityType.Length, SmartObject.UpdateOption.WithinModeling)
                : part.Scalars.CreateScalar(v, Scalar.DimensionalityType.Length, SmartObject.UpdateOption.WithinModeling);

            Point pt = part.Points.CreatePoint(make_scalar(ex, x), make_scalar(ey, y), make_scalar(ez, z), SmartObject.UpdateOption.WithinModeling);
            prop.SetValue(b, pt, null);
        }

        private void add_to_model_ref_set(Part part, List<Body> bodies, string name)
        {
            if (bodies.Count == 0) return;
            try
            {
                ReferenceSet model = part.GetAllReferenceSets().FirstOrDefault(r => string.Equals(r.Name, "MODEL", StringComparison.OrdinalIgnoreCase));
                if (model == null)
                {
                    model = part.CreateReferenceSet();
                    model.SetName("MODEL");
                }
                model.AddObjectsToReferenceSet(bodies.Cast<NXObject>().ToArray());
            }
            catch (NXException ex)
            {
                _warn($"{name}: MODEL 참조 세트를 만들지 못했습니다 ({ex.Message}). 실행 설정의 참조 세트를 'Entire Part'로 두면 문제없습니다.");
            }
        }
    }
}
