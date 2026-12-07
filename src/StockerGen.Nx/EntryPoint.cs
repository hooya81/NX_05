using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using NXOpen;
using StockerGen.Core;
using StockerGen.Core.Layout;
using StockerGen.Core.Model;
using StockerGen.Core.Output;
using StockerGen.Core.Validation;
using StockerGen.UI;

namespace StockerGen.Nx
{
    /// <summary>
    /// NX 진입점. File > Execute > NX Open... 에서 StockerGen.Nx.dll 을 선택해 실행한다.
    /// 입력 화면(MainForm)에서 "NX 생성"을 누르면 모델을 만든다.
    /// </summary>
    public static class EntryPoint
    {
        public static void Main(string[] args)
        {
            Session session = Session.GetSession();
            using var log = new Log(session);

            try
            {
                string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                string settingsPath = Path.Combine(dllDir, RunOptions.FileName);

                // 1) 입력 화면
                var options = RunOptions.load_options(settingsPath);
                var initial = frm_main.load_initial_config(options, out string note);
                if (note != null) log.write_warn(note);

                StockerConfig cfg;
                RunOptions run;
                System.Windows.Forms.Application.EnableVisualStyles();
                using (frm_main form = new frm_main(nxMode: true, initial, options, settingsPath))
                {
                    // NX 메인 창을 부모로 붙여 NX 뒤로 숨지 않게 한다
                    NXOpenUI.FormUtilities.SetApplicationIcon(form);
                    NXOpenUI.FormUtilities.ReparentForm(form);

                    if (form.ShowDialog() != DialogResult.OK)
                    {
                        log.write_info("취소했습니다.");
                        return;
                    }
                    cfg = form.Config;
                    run = form.Options;
                }

                // 2) 검증 (화면에서도 했지만 생성 직전에 한 번 더)
                var check = ConfigValidator.chk_config(cfg);
                check.Warnings.ForEach(log.write_warn);
                if (!check.Ok)
                {
                    check.Errors.ForEach(log.write_error);
                    show_message(NXMessageBox.DialogType.Error, $"조건표 오류 {check.Errors.Count}건. 정보 창을 확인하세요.");
                    return;
                }

                // 3) 배치 계산
                var builder = new LayoutBuilder(cfg);
                var layout = builder.make_layout();
                builder.Warnings.ForEach(log.write_warn);
                log.write_info($"배치 계산: 컴포넌트 {layout.Placements.Count}개, 고유 파트 {layout.DistinctVariants.Count()}개");

                // 4) 결과 폴더 (기존 결과를 덮어쓰지 않는다)
                string jobDir = Path.Combine(run.OutputDir, run.get_job_name());
                if (Directory.Exists(jobDir) && Directory.EnumerateFileSystemEntries(jobDir).Any())
                {
                    show_message(NXMessageBox.DialogType.Error, $"결과 폴더가 이미 있습니다: {jobDir}\n작업 이름을 바꾸거나 비워 두세요.");
                    return;
                }
                Directory.CreateDirectory(Path.Combine(jobDir, "parts"));
                log.set_log_file(Path.Combine(jobDir, "StockerGen.log"));
                log.write_info("결과 폴더: " + jobDir);

                // 이번 실행에 쓴 조건표를 결과와 함께 남긴다 (나중에 불러와 수정 가능)
                ConfigWriter.save_config(cfg, Path.Combine(jobDir, "input"));

                // 5) NX 모델 생성
                new StockerNxBuilder(session, run, jobDir, log).make_assembly(layout);

                log.write_info($"완료. 경고 {log.WarningCount}건.");
                show_message(NXMessageBox.DialogType.Information,
                    $"스토커 생성 완료\n{jobDir}\\STK_TOP.prt\n경고 {log.WarningCount}건");
            }
            catch (NXException ex)
            {
                log.write_error($"NX 오류 {ex.ErrorCode}: {ex.Message}\n{ex.StackTrace}");
                show_message(NXMessageBox.DialogType.Error, "NX 오류: " + ex.Message);
            }
            catch (Exception ex)
            {
                log.write_error(ex.ToString());
                show_message(NXMessageBox.DialogType.Error, ex.Message);
            }
        }

        /// <summary>실행이 끝나면 DLL을 바로 내려 다시 빌드할 수 있게 한다.</summary>
        public static int GetUnloadOption(string arg) => (int)Session.LibraryUnloadOption.Immediately;

        private static void show_message(NXMessageBox.DialogType type, string msg) =>
            NXOpen.UI.GetUI().NXMessageBox.Show("StockerGen", type, msg);
    }
}
