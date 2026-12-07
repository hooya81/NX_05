using System;
using System.IO;
using System.Windows.Forms;
using StockerGen.Core;

namespace StockerGen.UI
{
    /// <summary>단독 실행 진입점. NX 없이 조건표를 편집하고 CSV로 저장한다.</summary>
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, RunOptions.FileName);
            var options = RunOptions.load_options(settingsPath);
            var cfg = frm_main.load_initial_config(options, out string note);

            using frm_main form = new frm_main(nxMode: false, cfg, options, settingsPath);
            if (note != null) form.Shown += (s, e) => MessageBox.Show(form, note, "StockerGen");
            Application.Run(form);
        }
    }
}
