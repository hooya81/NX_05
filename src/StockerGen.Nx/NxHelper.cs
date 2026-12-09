using System;
using System.Collections.Generic;
using System.Globalization;
using NXOpen;
using NXOpen.Assemblies;
using StockerGen.Core.Layout;
// NXOpen 타입과 이름이 겹치지 않도록 StockerGen 쪽 타입을 명시
using Vec3 = StockerGen.Core.Layout.Vec3;
using Rot = StockerGen.Core.Layout.Rot;

namespace StockerGen.Nx
{
    /// <summary>
    /// NX Open 호출을 한곳에 모은다. NX 버전에 따라 API 시그니처가 다르면 이 파일만 고치면 된다.
    /// </summary>
    public class NxHelper
    {
        private readonly Session _s;
        private readonly Log _log;

        public NxHelper(Session s, Log log)
        {
            _s = s;
            _log = log;
        }

        /// <summary>
        /// 템플릿을 열어 표시 파트로 만든 뒤 새 이름으로 저장한다(Save As).
        /// 반환된 파트는 새 파일 이름으로 세션에 남고, 템플릿 원본은 바뀌지 않는다.
        /// </summary>
        public Part make_from_template(string templatePath, string newPath)
        {
            BasePart bp = _s.Parts.OpenActiveDisplay(templatePath, DisplayPartOption.AllowAdditional, out PartLoadStatus load);
            write_load_status(load, templatePath);

            PartSaveStatus save = bp.SaveAs(newPath);
            write_save_status(save, newPath);
            return (Part)bp;
        }

        /// <summary>표시 파트를 바꾼다. AddComponent / Expression 편집 대상 파트를 작업 파트로 만들기 위해 쓴다.</summary>
        public void set_display(Part part)
        {
            PartCollection.SdpsStatus st = _s.Parts.SetActiveDisplay(
                part, DisplayPartOption.AllowAdditional, PartDisplayPartWorkPartOption.UseLast, out PartLoadStatus load);
            write_load_status(load, part.Leaf);
        }

        /// <summary>
        /// 결과 표시: 최상위 ASY를 표시 파트로 만들고 등각 보기 + 화면 맞춤.
        /// 생성 중에는 표시 파트를 여러 번 바꾸므로 마지막에 한 번 정리해야 잔상 없이 보인다.
        /// </summary>
        public void show_result(Part top)
        {
            set_display(top);
            _s.Parts.SetWork(top);  // 작업 파트도 최상위로
            try
            {
                top.ModelingViews.WorkView.Orient(View.Canned.Isometric, View.ScaleAdjustment.Fit);
            }
            catch (NXException ex)
            {
                _log.write_warn($"결과 화면 맞춤 실패 ({ex.Message}). NX에서 Ctrl+F(화면 맞춤)를 눌러 주세요.");
            }
        }

        public void save_part(Part part, bool withComponents)
        {
            PartSaveStatus st = part.Save(
                withComponents ? BasePart.SaveComponents.True : BasePart.SaveComponents.False,
                BasePart.CloseAfterSave.False);
            write_save_status(st, part.Leaf);
        }

        // ------------------------------------------------------------------
        // Expression
        // ------------------------------------------------------------------

        /// <summary>
        /// 파트의 기존 Expression 값을 바꾼다. 템플릿에 없는 이름은 경고만 남긴다.
        /// 문자열 Expression이면 값에 따옴표를 붙인다.
        /// </summary>
        public void set_expressions(Part part, IReadOnlyDictionary<string, string> values)
        {
            if (values.Count == 0) return;

            var byName = new Dictionary<string, Expression>(StringComparer.OrdinalIgnoreCase);
            foreach (Expression e in part.Expressions) byName[e.Name] = e;

            Session.UndoMarkId mark = _s.SetUndoMark(Session.MarkVisibility.Invisible, "StockerGen expressions");
            foreach (var kv in values)
            {
                if (!byName.TryGetValue(kv.Key, out var expr))
                {
                    _log.write_warn($"{part.Leaf}: Expression '{kv.Key}'가 템플릿에 없습니다. 값 {kv.Value}을(를) 적용하지 못했습니다.");
                    continue;
                }
                expr.RightHandSide = chk_string(expr) ? get_quoted(kv.Value) : kv.Value;
            }

            int errs = _s.UpdateManager.DoUpdate(mark);
            if (errs > 0) _log.write_warn($"{part.Leaf}: 모델 업데이트 오류 {errs}건. 템플릿 형상이 이 값 범위를 지원하는지 확인하세요.");
        }

        /// <summary>레이아웃 파트용: 있으면 수정, 없으면 새로 만든다.</summary>
        public void set_expression(Part part, string name, string value, bool isLength, bool isString)
        {
            Expression existing = null;
            foreach (Expression e in part.Expressions)
                if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) { existing = e; break; }

            if (existing != null)
            {
                existing.RightHandSide = isString ? get_quoted(value) : value;
                return;
            }

            if (isString)
                part.Expressions.CreateExpression("String", $"{name}={get_quoted(value)}");
            else if (isLength)
                part.Expressions.CreateWithUnits($"{name}={value}", part.UnitCollection.FindObject("MilliMeter"));
            else
                part.Expressions.CreateExpression("Number", $"{name}={value}");
        }

        private static bool chk_string(Expression e) =>
            string.Equals(e.Type, "String", StringComparison.OrdinalIgnoreCase);

        private static string get_quoted(string v) => "\"" + (v ?? "").Replace("\"", "") + "\"";

        // ------------------------------------------------------------------
        // 조립 / 좌표계
        // ------------------------------------------------------------------

        /// <summary>
        /// assy(표시 파트여야 함)에 컴포넌트를 절대 위치로 추가한다. 조립 제약조건은 쓰지 않는다.
        /// NX 버전에 따라 마지막에 bool 인자가 하나 더 있는 오버로드만 있을 수 있다. 컴파일 오류가 나면 이 줄을 고칠 것.
        /// </summary>
        public Component add_component(Part assy, Part child, string refSet, string name, Vec3 origin, Rot rot)
        {
            Component c = assy.ComponentAssembly.AddComponent(
                child, refSet, name, get_point(origin), get_matrix(rot), -1, out PartLoadStatus load);
            write_load_status(load, child.Leaf);
            return c;
        }

        public void make_csys(Part part, string name, Vec3 origin, Rot rot)
        {
            NXMatrix m = part.NXMatrices.Create(get_matrix(rot));
            CartesianCoordinateSystem cs = part.CoordinateSystems.CreateCoordinateSystem(get_point(origin), m, false);
            cs.SetName(name);
        }

        public static Point3d get_point(Vec3 v) => new Point3d(v.X, v.Y, v.Z);

        public static Matrix3x3 get_matrix(Rot r) => new Matrix3x3
        {
            Xx = r.Xx, Xy = r.Xy, Xz = r.Xz,
            Yx = r.Yx, Yy = r.Yy, Yz = r.Yz,
            Zx = r.Zx, Zy = r.Zy, Zz = r.Zz
        };

        // ------------------------------------------------------------------

        private void write_load_status(PartLoadStatus st, string what)
        {
            if (st == null) return;
            try
            {
                for (int i = 0; i < st.NumberUnloadedParts; i++)
                    _log.write_warn($"{what}: 하위 파트를 불러오지 못했습니다 - {st.GetPartName(i)} ({st.GetStatusDescription(i)})");
            }
            finally { st.Dispose(); }
        }

        private void write_save_status(PartSaveStatus st, string what)
        {
            if (st == null) return;
            try
            {
                for (int i = 0; i < st.NumberUnsavedParts; i++)
                    _log.write_warn($"{what}: 저장 실패 - {st.GetPart(i)?.Leaf} ({st.GetStatus(i)})");
            }
            finally { st.Dispose(); }
        }

        public static string get_num_text(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
