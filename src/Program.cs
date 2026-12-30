using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;

[assembly: AssemblyTitle("Win10SearchBox")]
[assembly: AssemblyDescription("Win10 任务栏搜索框（C# WinForms + Everything）")]
[assembly: AssemblyProduct("Win10SearchBox")]
[assembly: AssemblyVersion("1.5.7.0")]
[assembly: AssemblyFileVersion("1.5.7.0")]
[assembly: AssemblyInformationalVersion("1.5.7")]

namespace TaskbarSearch
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "Win10SearchBox_SingleInstance_v1", out created))
            {
                if (args.Length > 0 && args[0] == "--selftest")
                {
                    string outFile = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "win10search_selftest.txt");
                    RunSelfTest(outFile);
                    return 0;
                }
                if (created == false) return 0;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new SearchForm());
            }
            return 0;
        }

        private static void RunSelfTest(string outFile)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                sb.AppendLine("selftest start " + DateTime.Now.ToString("s"));
                sb.AppendLine("CommonStartMenu=" + Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu));
                sb.AppendLine("UserStartMenu=" + Environment.GetFolderPath(Environment.SpecialFolder.StartMenu));
                List<ResultItem> allApps = SearchEngine.DebugGetApps();
                sb.AppendLine("apps_count=" + allApps.Count);
                for (int ai = 0; ai < allApps.Count && ai < 8; ai++) sb.AppendLine("APP " + allApps[ai].Title + " => " + allApps[ai].Target);
                SearchForm.EnsureEverythingRunning();
                Thread.Sleep(2500);
                string[] queries = new string[] { "xlsx", "Brave", "显示", "mysql", "src", "node_modules", "svg", "js", "Reader.exe", "极不可能匹配的字符串zzzz" };
                for (int q = 0; q < queries.Length; q++)
                {
                    sb.AppendLine("==== QUERY: " + queries[q]);
                    Stopwatch sw = Stopwatch.StartNew();
                    List<ResultItem> items = SearchEngine.Search(queries[q]);
                    sw.Stop();
                    sb.AppendLine("QUERY_MS=" + sw.ElapsedMilliseconds + " COUNT=" + items.Count);
                    for (int i = 0; i < items.Count; i++)
                    {
                        ResultItem it = items[i];
                        sb.AppendLine(string.Format("{0}|{1}|{2}|{3}", it.Kind, it.Title, it.Subtitle, it.Target));
                    }
                }
                sb.AppendLine("selftest done " + DateTime.Now.ToString("s"));
            }
            catch (Exception ex)
            {
                sb.AppendLine("selftest error: " + ex.ToString());
            }
            try
            {
                File.WriteAllText(outFile, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
