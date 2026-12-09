using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using NXOpen;
using StockerGen.Core;
using StockerGen.Core.Layout;

namespace StockerGen.TemplateGen
{
    /// <summary>
    /// 템플릿 파트 생성 도구. File > Execute > NX Open... 에서 StockerGen.TemplateGen.dll 을 실행한다.
    /// 템플릿 폴더: 같은 폴더의 StockerGen.settings 의 TemplateDir, 없으면 폴더를 고르게 한다.
    /// 이미 있는 템플릿은 덮어쓸지 묻는다 (직접 다듬은 템플릿을 실수로 지우지 않도록).
    /// </summary>
    public static class TemplateEntry
    {
        public static void Main(string[] args)
        {
            Session s = Session.GetSession();
            ListingWindow lw = s.ListingWindow;
            lw.Open();
            int warnings = 0;
            void write_info(string m) => lw.WriteLine(m);
            void write_warn(string m) { warnings++; lw.WriteLine("[경고] " + m); }

            try
            {
                // 정의 자체의 오류는 NX 작업 전에 거른다
                var problems = TemplateCatalog.chk_all();
                if (problems.Count > 0)
                {
                    problems.ForEach(p => write_info("[오류] " + p));
                    show_message(NXMessageBox.DialogType.Error, "템플릿 정의 오류. 정보 창을 확인하세요.");
                    return;
                }

                string dir = get_folder();
                if (dir == null) { write_info("취소했습니다."); return; }
                Directory.CreateDirectory(dir);

                var existing = TemplateCatalog.All.Where(t => File.Exists(Path.Combine(dir, t.Name + ".prt"))).ToList();
                bool overwrite = false;
                if (existing.Count > 0)
                {
                    var answer = MessageBox.Show(
                        $"템플릿 폴더에 이미 있는 파일이 {existing.Count}개 있습니다.\n\n" +
                        string.Join(", ", existing.Take(8).Select(t => t.Name + ".prt")) + (existing.Count > 8 ? " ..." : "") +
                        "\n\n예 = 모두 새로 만들기 (덮어쓰기)\n아니요 = 없는 것만 만들기\n취소 = 중단",
                        "StockerGen 템플릿 생성", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (answer == DialogResult.Cancel) { write_info("취소했습니다."); return; }
                    overwrite = answer == DialogResult.Yes;
                }

                // 같은 이름의 파트가 세션에 열려 있으면 새로 만들 수 없으므로 닫아 둔다
                var builder = new TemplatePartBuilder(s, write_warn);
                int made = 0, skipped = 0;
                foreach (var spec in TemplateCatalog.All)
                {
                    string path = Path.Combine(dir, spec.Name + ".prt");
                    if (File.Exists(path) && !overwrite) { skipped++; continue; }
                    close_if_loaded(s, path);
                    try
                    {
                        builder.make_part(spec, path);
                        made++;
                        write_info($"생성: {spec.Name}.prt  - {spec.Description}  " +
                             $"(입력 {string.Join(", ", spec.Inputs.Select(e => e.Name))})");
                    }
                    catch (NXException ex)
                    {
                        write_warn($"{spec.Name}: 만들지 못했습니다 ({builder.CurrentStep} 단계) - {ex.Message}");
                        close_if_loaded(s, path);  // 만들다 만 파트는 저장하지 않고 닫음
                    }
                }

                write_info($"완료: 생성 {made}개, 건너뜀 {skipped}개, 경고 {warnings}건. 폴더: {dir}");
                show_message(NXMessageBox.DialogType.Information,
                    $"템플릿 생성 완료\n생성 {made}개, 건너뜀 {skipped}개, 경고 {warnings}건\n{dir}");
            }
            catch (Exception ex)
            {
                write_info("[오류] " + ex);
                show_message(NXMessageBox.DialogType.Error, ex.Message);
            }
        }

        public static int GetUnloadOption(string arg) => (int)Session.LibraryUnloadOption.Immediately;

        private static string get_folder()
        {
            string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            var options = RunOptions.load_options(Path.Combine(dllDir, RunOptions.FileName));

            using var dlg = new FolderBrowserDialog
            {
                Description = "템플릿 파트를 만들 폴더 (입력 화면 '4. 실행 설정'의 템플릿 폴더와 같게)",
                SelectedPath = options.TemplateDir ?? ""
            };
            return dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedPath : null;
        }

        private static void close_if_loaded(Session s, string path)
        {
            var loaded = new System.Collections.Generic.List<BasePart>();
            foreach (BasePart p in s.Parts) loaded.Add(p); // 닫는 동안 컬렉션이 바뀌므로 먼저 복사
            foreach (var p in loaded)
                if (string.Equals(p.FullPath, path, StringComparison.OrdinalIgnoreCase))
                    p.Close(BasePart.CloseWholeTree.False, BasePart.CloseModified.CloseModified, null);
        }

        private static void show_message(NXMessageBox.DialogType type, string msg) =>
            NXOpen.UI.GetUI().NXMessageBox.Show("StockerGen 템플릿 생성", type, msg);
    }
}
