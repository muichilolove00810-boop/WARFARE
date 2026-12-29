// Starts the game after bringing it up to date. Every update list is signed; nothing is replaced before all of it has arrived and been checked.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.IO.Compression; using System.Net; using System.Security.Cryptography; using System.Text; using System.Threading; using System.Web.Script.Serialization; using System.Windows.Forms; using System.Reflection; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
[assembly: AssemblyTitle("WARFARE")] [assembly: AssemblyProduct("WARFARE")] [assembly: AssemblyVersion("1.0.0.0")]
class Chunk { public string h; public long n; public long s; public bool z; public string t; }
class Item { public string p; public long size; public string sha; public List<Chunk> chunks; }
class List_ { public string version; public string notes; public string repo; public List<Item> files; }
[ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")] interface IShellLinkW
{
	void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, uint g); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
	void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
	void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
	void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr w, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
}
[StructLayout(LayoutKind.Sequential, Pack = 4)] struct PKey { public Guid f; public uint id; }
[StructLayout(LayoutKind.Sequential)] struct PVar { public ushort vt, a, b, c; public IntPtr p, q; }
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")] interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out PKey k); void GetValue(ref PKey k, out PVar v); void SetValue(ref PKey k, ref PVar v); void Commit(); }
class Launcher : Form
{
	const string Key = "@KEY@";
	static readonly string Root = AppDomain.CurrentDomain.BaseDirectory; readonly ProgressBar bar = new ProgressBar(); readonly Label msg = new Label(); readonly Button skip = new Button(); volatile bool stop; static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 64 << 20 };
	bool auto, wait; List_ mine; List<string> src = new List<string>();
	Launcher(string[] a)
	{
		auto = Array.IndexOf(a, "-check") >= 0; wait = Array.IndexOf(a, "-wait") >= 0; Text = "WARFARE"; try { Icon = Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName); } catch { } ClientSize = new Size(520, 150); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(24, 27, 25); ForeColor = Color.White; Font = new Font("Malgun Gothic", 10f);
		msg.SetBounds(24, 22, 472, 44); msg.Text = "새 버전을 확인하는 중…"; bar.SetBounds(24, 70, 472, 18); bar.Style = ProgressBarStyle.Marquee; skip.SetBounds(356, 104, 140, 32); skip.Text = "그냥 시작"; skip.FlatStyle = FlatStyle.Flat; skip.Click += delegate { stop = true; skip.Enabled = false; }; Controls.Add(msg); Controls.Add(bar); Controls.Add(skip);
		Shown += delegate { new Thread(Work) { IsBackground = true }.Start(); }; FormClosing += delegate { stop = true; };
	}
	void Ui(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { } }
	static void Log(string s) { try { File.AppendAllText(Path.Combine(Root, "update.log"), DateTime.Now.ToString("s") + " " + s + "\r\n"); } catch { } }
	static byte[] Get(string u, int ms, long max)
	{
		HttpWebRequest q = (HttpWebRequest)WebRequest.Create(u); q.Timeout = ms; q.ReadWriteTimeout = 30000; q.UserAgent = "game-updater"; q.Proxy = null;
		using (WebResponse r = q.GetResponse()) using (Stream s = r.GetResponseStream()) using (MemoryStream m = new MemoryStream()) { byte[] b = new byte[1 << 16]; int k; while ((k = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, k); if (m.Length > max) throw new Exception("too large"); } return m.ToArray(); }
	}
	const string Id = "WARFARE.Game"; [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string s);
	static string Target(string lnk) { IShellLinkW l = (IShellLinkW)new ShellLink(); try { ((IPersistFile)l).Load(lnk, 0); StringBuilder s = new StringBuilder(1024); l.GetPath(s, 1024, IntPtr.Zero, 0); return s.ToString(); } catch { return ""; } finally { Marshal.ReleaseComObject(l); } }
	/// a shortcut on the desktop, only when there is none that works
	static void Desk(string dir)
	{
		try
		{
			string me = Process.GetCurrentProcess().MainModule.FileName, exe = Path.GetFileName(me); if (dir == null && me.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)) return; string at = dir ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); if (at == "" || !Directory.Exists(at)) return; string free = null;
			foreach (string d in dir != null ? new[] { dir } : new[] { at, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) }) if (d != "" && Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.lnk")) { string t = Target(f); if (!string.Equals(Path.GetFileName(t), exe, StringComparison.OrdinalIgnoreCase)) continue; if (File.Exists(t)) return; if (d == at) free = f; }
			string n = free ?? Path.Combine(at, "WARFARE.lnk"); if (free == null && File.Exists(n)) n = Path.Combine(at, "WARFARE 게임.lnk"); if (free == null && File.Exists(n)) return;
			IShellLinkW l = (IShellLinkW)new ShellLink(); l.SetPath(me); l.SetWorkingDirectory(Path.GetDirectoryName(me)); l.SetIconLocation(me, 0); l.SetDescription("WARFARE");
			IPropertyStore p = (IPropertyStore)l; PKey k = new PKey { f = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = 5 }; PVar v = new PVar { vt = 31, p = Marshal.StringToCoTaskMemUni(Id) }; p.SetValue(ref k, ref v); p.Commit(); Marshal.FreeCoTaskMem(v.p);
			((IPersistFile)l).Save(n, true); Marshal.ReleaseComObject(l); Log("desktop shortcut made");
		}
		catch (Exception e) { Log("desktop shortcut: " + e.Message); }
	}
	static string Hex(byte[] b) { StringBuilder s = new StringBuilder(); foreach (byte x in b) s.Append(x.ToString("x2")); return s.ToString(); }
	static List_ Check(byte[] j, byte[] sig)
	{
		using (RSACryptoServiceProvider r = new RSACryptoServiceProvider()) { r.PersistKeyInCsp = false; r.FromXmlString(Key); if (!r.VerifyData(j, "SHA256", sig)) throw new Exception("bad signature"); } return Js.Deserialize<List_>(Encoding.UTF8.GetString(j));
	}
	static string Safe(string p) { string f = Path.GetFullPath(Path.Combine(Root, p.Replace('/', '\\'))); if (!f.StartsWith(Path.GetFullPath(Root), StringComparison.OrdinalIgnoreCase) || p.Contains("..") || p.IndexOf("/Saved/", StringComparison.OrdinalIgnoreCase) >= 0) throw new Exception("bad path " + p); return f; }
	static bool Running() { foreach (Process p in Process.GetProcessesByName("WARFARE")) try { if (p.MainModule.FileName.StartsWith(Root, StringComparison.OrdinalIgnoreCase)) return true; } catch { return true; } return false; }
	void Work()
	{
		try { Update_(); } catch (Exception e) { Log("update skipped: " + e.Message); }
		if (auto) { Ui(Close); return; } string g = Path.Combine(Root, "WARFARE.exe"); try { if (File.Exists(g)) { Process.Start(new ProcessStartInfo(g) { WorkingDirectory = Root, UseShellExecute = false }); } else { Ui(delegate { MessageBox.Show(this, "게임 파일을 찾지 못했습니다. 인터넷 연결을 확인하고 다시 실행하세요.", "WARFARE"); Close(); }); return; } } catch (Exception e) { Log(e.Message); } Ui(Close);
	}
	void Update_()
	{
		ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; foreach (string f in Directory.GetFiles(Root, "*.old")) try { File.Delete(f); } catch { }
		string cfg = Path.Combine(Root, "update.json"), vf = Path.Combine(Root, "version.json"); if (!File.Exists(cfg)) return; src = Js.Deserialize<List<string>>(File.ReadAllText(cfg)); if (File.Exists(vf)) mine = Js.Deserialize<List_>(File.ReadAllText(vf)); for (int i = 0; wait && i < 80 && !stop && Running(); i++) Thread.Sleep(500); if (Running()) return;	// -wait: the game started this and is closing
		List_ best = null; byte[] raw = null; string from = null; foreach (string s in src) { if (stop) return; try { byte[] j = Get(s + "manifest.json", 6000, 32 << 20), g = Get(s + "manifest.sig", 6000, 4096); List_ l = Check(j, g); if (best == null || new Version(l.version) > new Version(best.version)) { best = l; raw = j; from = s; } else if (l.version == best.version && from.StartsWith("https://github.com/")) from = s; } catch (Exception e) { Log(s + ": " + e.Message); } }
		if (best == null || (mine != null && new Version(best.version) <= new Version(mine.version))) return; Log("update " + (mine == null ? "none" : mine.version) + " -> " + best.version + " from " + from);
		Dictionary<string, Item> old = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase); if (mine != null && mine.files != null) foreach (Item i in mine.files) old[i.p] = i;
		// what the installed files already contain
		Dictionary<string, KeyValuePair<string, long>> have = new Dictionary<string, KeyValuePair<string, long>>(); foreach (Item i in old.Values) { string f = Safe(i.p); if (!File.Exists(f) || new FileInfo(f).Length != i.size) continue; long o = 0; foreach (Chunk c in i.chunks) { have[c.h] = new KeyValuePair<string, long>(f, o); o += c.n; } }
		List<Item> todo = new List<Item>(); long total = 0, done = 0; foreach (Item i in best.files) { Item o; string f = Safe(i.p); if (old.TryGetValue(i.p, out o) && o.sha == i.sha && File.Exists(f) && new FileInfo(f).Length == i.size) continue; todo.Add(i); foreach (Chunk c in i.chunks) if (!have.ContainsKey(c.h)) total += c.s; }
		string ver = best.version; Ui(delegate { bar.Style = ProgressBarStyle.Continuous; bar.Maximum = 1000; });
		foreach (Item i in todo)
		{
			string f = Safe(i.p), n = f + ".new"; Directory.CreateDirectory(Path.GetDirectoryName(f));
			using (SHA256 sha = SHA256.Create()) using (FileStream o = new FileStream(n, FileMode.Create))
			{
				foreach (Chunk c in i.chunks)
				{
					if (stop) { o.Close(); return; } byte[] b = null; KeyValuePair<string, long> at; if (have.TryGetValue(c.h, out at)) { b = new byte[c.n]; using (FileStream r = File.OpenRead(at.Key)) { r.Position = at.Value; int k = 0, x; while (k < b.Length && (x = r.Read(b, k, b.Length - k)) > 0) k += x; } using (SHA256 h = SHA256.Create()) if (Hex(h.ComputeHash(b)) != c.h) b = null; }
					if (b == null) { b = Fetch(best, c, from); done += c.s; long d = done; Ui(delegate { msg.Text = "버전 " + ver + " 받는 중…  " + (d >> 20) + " / " + (total >> 20) + " MB"; bar.Value = (int)Math.Min(1000, d * 1000 / Math.Max(1, total)); }); }
					o.Write(b, 0, b.Length); sha.TransformBlock(b, 0, b.Length, null, 0);
				}
				sha.TransformFinalBlock(new byte[0], 0, 0); if (Hex(sha.Hash) != i.sha) throw new Exception("damaged " + i.p);
			}
		}
		if (stop) return; Ui(delegate { msg.Text = "버전 " + ver + " 설치 중…"; skip.Enabled = false; }); string me = Process.GetCurrentProcess().MainModule.FileName;
		foreach (Item i in todo) { string f = Safe(i.p); if (string.Equals(f, me, StringComparison.OrdinalIgnoreCase)) { string z = Path.Combine(Root, Guid.NewGuid().ToString("N") + ".old"); File.Move(f, z); } else if (File.Exists(f)) File.Delete(f); File.Move(f + ".new", f); }
		HashSet<string> keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (Item i in best.files) keep.Add(i.p); foreach (string p in old.Keys) if (!keep.Contains(p)) try { File.Delete(Safe(p)); } catch { } File.WriteAllBytes(vf, raw); Log("now " + ver);
	}
	byte[] Fetch(List_ l, Chunk c, string from)
	{
		List<string> u = new List<string>(); if (from.StartsWith("https://github.com/")) u.Add("https://github.com/" + l.repo + "/releases/download/" + c.t + "/" + c.h + ".bin"); foreach (string s in src) if (!s.StartsWith("https://github.com/")) u.Add(s + "chunk/" + c.h); if (!from.StartsWith("https://github.com/")) u.Add("https://github.com/" + l.repo + "/releases/download/" + c.t + "/" + c.h + ".bin"); Exception last = null;
		for (int t = 0; t < 3; ++t) foreach (string x in u) { if (stop) throw new Exception("stopped"); try { byte[] b = Get(x, 15000, 80 << 20); if (b.Length != c.s) throw new Exception("short"); if (c.z) using (GZipStream g = new GZipStream(new MemoryStream(b), CompressionMode.Decompress)) using (MemoryStream m = new MemoryStream((int)c.n)) { g.CopyTo(m); b = m.ToArray(); } using (SHA256 h = SHA256.Create()) if (Hex(h.ComputeHash(b)) != c.h) throw new Exception("damaged"); return b; } catch (Exception e) { last = e; } } throw last;
	}
	[STAThread] static void Main(string[] a)
	{
		foreach (string s in a) if (s.StartsWith("-desk=")) { Desk(s.Substring(6)); return; }
		try { SetCurrentProcessExplicitAppUserModelID(Id); } catch { } if (Array.IndexOf(a, "-check") < 0) Desk(null); Application.EnableVisualStyles(); Application.Run(new Launcher(a));
	}
}
