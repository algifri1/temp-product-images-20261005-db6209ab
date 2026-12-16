using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Algifri {
    public sealed class ScanResult {
        public readonly Dictionary<string,long> Groups = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string,long> Categories = new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Matches = new List<string>();
        public int Files, Skipped, SearchSkipped, Visited;
        public long Bytes;
        public bool Limited;
        public int ExtraMatches;
    }
    public static class Engine {
        public const int Limit = 200000;
        public const int MaxResults = 1000;
        public const int TextLimit = 2*1024*1024;
        static readonly HashSet<string> TextExt = new HashSet<string>(new[]{".txt",".md",".csv",".tsv",".log",".json",".xml",".html",".htm",".css",".js",".ts",".py",".rs",".cs",".ini",".toml",".yaml",".yml",".sql"},StringComparer.OrdinalIgnoreCase);
        static void Add(Dictionary<string,long> map,string key,long size) {
            long old; map.TryGetValue(key,out old); map[key]=old+size;
        }
        public static string Category(string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(new[]{".jpg",".jpeg",".png",".gif",".webp",".heic",".svg",".bmp",".tiff"}.Contains(ext)) return "صور";
            if(new[]{".mp4",".mov",".mkv",".avi",".webm",".mp3",".wav",".flac"}.Contains(ext)) return "وسائط";
            if(new[]{".zip",".rar",".7z",".tar",".gz",".iso"}.Contains(ext)) return "أرشيفات";
            if(new[]{".exe",".msi",".msix",".dll"}.Contains(ext)) return "برامج ومثبتات";
            if(new[]{".pdf",".doc",".docx",".xls",".xlsx",".ppt",".pptx"}.Contains(ext)||TextExt.Contains(ext)) return "مستندات ونصوص";
            return "أخرى";
        }
        public static bool IsLink(string path) {
            return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;
        }
        public static ScanResult Scan(string root,string query,CancellationToken token,Action<int> progress) {
            root=Path.GetFullPath(root);
            if(!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
            if(IsLink(root)) throw new IOException("Select a real local folder, not a junction or link.");
            var result=new ScanResult();
            var todo=new Stack<Tuple<string,string>>();
            todo.Push(Tuple.Create(root,"(ملفات المجلد مباشرة)"));
            bool search=!String.IsNullOrWhiteSpace(query);
            while(todo.Count>0) {
                token.ThrowIfCancellationRequested();
                var item=todo.Pop();
                try {
                    if(IsLink(item.Item1)) {result.Skipped++;continue;}
                    // Enumerate lazily; never descend into links or reparse points.
                    foreach(string entry in Directory.EnumerateFileSystemEntries(item.Item1)) {
                        token.ThrowIfCancellationRequested();
                        if(++result.Visited>Limit){result.Limited=true;return result;}
                        if(result.Visited%256==0&&progress!=null) progress(result.Visited);
                        try {
                            FileAttributes a=File.GetAttributes(entry);
                            if((a&FileAttributes.ReparsePoint)!=0){result.Skipped++;continue;}
                            if((a&FileAttributes.Directory)!=0){
                                todo.Push(Tuple.Create(entry,item.Item1==root?entry:item.Item2));
                                continue;
                            }
                            var f=new FileInfo(entry);long size=f.Length;
                            result.Files++;result.Bytes+=size;
                            Add(result.Groups,item.Item2,size);Add(result.Categories,Category(entry),size);
                            if(search) {
                                if(!TextExt.Contains(f.Extension)||size>TextLimit){result.SearchSkipped++;continue;}
                                bool found=false;
                                // Bound reads even if file grows after the length check.
                                using(var stream=new FileStream(entry,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                                using(var reader=new StreamReader(stream,Encoding.UTF8,true,4096)) {
                                    var data=new char[TextLimit];int count=reader.ReadBlock(data,0,data.Length);
                                    found=new string(data,0,count).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
                                }
                                if(found){if(result.Matches.Count<MaxResults)result.Matches.Add(entry);else result.ExtraMatches++;}
                            }
                        } catch(UnauthorizedAccessException){result.Skipped++;}
                          catch(IOException){result.Skipped++;}
                          catch(System.Security.SecurityException){result.Skipped++;}
                    }
                } catch(UnauthorizedAccessException){result.Skipped++;}
                  catch(IOException){result.Skipped++;}
                  catch(System.Security.SecurityException){result.Skipped++;}
            }
            return result;
        }
        public static string Size(long n) {
            string[] units={"B","KB","MB","GB","TB"};double v=n;int i=0;
            while(v>=1024&&i<units.Length-1){v/=1024;i++;}
            return v.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+" "+units[i];
        }
    }
    public sealed class ProjectItem {
        public string Name,Path;
        public ProjectItem(string n,string p){Name=n;Path=p;}
    }
    public static class Projects {
        public static List<ProjectItem> Load(string file) {
            var items=new List<ProjectItem>();if(!File.Exists(file))return items;
            foreach(string line in File.ReadAllLines(file,Encoding.UTF8)){
                var a=line.Split('\t');if(a.Length!=2)continue;
                try{items.Add(new ProjectItem(Encoding.UTF8.GetString(Convert.FromBase64String(a[0])),Encoding.UTF8.GetString(Convert.FromBase64String(a[1]))));}catch(FormatException){}
            }
            return items;
        }
        public static void Save(string file,List<ProjectItem> items) {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllLines(tmp,items.Select(x=>Convert.ToBase64String(Encoding.UTF8.GetBytes(x.Name))+"\t"+Convert.ToBase64String(Encoding.UTF8.GetBytes(x.Path))),Encoding.UTF8);
                if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
    public sealed class WorkspaceForm:Form {
        TextBox root=new TextBox(),query=new TextBox(),projectName=new TextBox();
        ListView storage=new ListView(),results=new ListView(),projects=new ListView();
        Label scanInfo=new Label(),searchInfo=new Label();
        Button scan=new Button(),search=new Button(),cancel=new Button(),cancelSearch=new Button();
        CancellationTokenSource running;
        readonly string db=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","data","workspace-projects.tsv");
        List<ProjectItem> items;
        readonly Color bg=Color.FromArgb(20,25,34),panel=Color.FromArgb(31,39,52),ink=Color.FromArgb(232,238,246),accent=Color.FromArgb(31,111,160);
        public WorkspaceForm(string initial){
            Text="ALGIFRI Workspace | مختبر الجفري V0.5";Width=1100;Height=740;MinimumSize=new Size(850,560);
            StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",11);BackColor=bg;ForeColor=ink;RightToLeft=RightToLeft.Yes;RightToLeftLayout=true;
            var main=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(15),BackColor=bg};
            main.RowStyles.Add(new RowStyle(SizeType.Absolute,65));main.RowStyles.Add(new RowStyle(SizeType.Absolute,55));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(main);
            var title=new Label{Text="ALGIFRI WORKSPACE   |   مركز إدارة الملفات والمشاريع",Dock=DockStyle.Fill,Font=new Font("Segoe UI",17,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,ForeColor=ink};main.Controls.Add(title,0,0);
            var pathRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,130));
            pathRow.Controls.Add(new Label{Text="مسار العمل",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);root.Dock=DockStyle.Fill;root.RightToLeft=RightToLeft.No;root.Text=Directory.Exists(initial)?initial:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);pathRow.Controls.Add(root,1,0);
            var browse=Button("اختيار مجلد",delegate{Choose();});pathRow.Controls.Add(browse,2,0);main.Controls.Add(pathRow,0,1);
            var tabs=new TabControl{Dock=DockStyle.Fill,RightToLeft=RightToLeft.Yes,RightToLeftLayout=true};main.Controls.Add(tabs,0,2);
            var s=Page(tabs,"تحليل التخزين");var q=Page(tabs,"البحث في النصوص");var p=Page(tabs,"المشاريع");
            scan=Button("تحليل المجلد",async delegate{await Run(false);});cancel=Button("إلغاء",delegate{if(running!=null)running.Cancel();});cancel.Enabled=false;
            scanInfo=Info("قراءة فقط. لا حذف ولا نقل. الأحجام منطقية؛ قد تشمل روابط صلبة متكررة.");
            SetupList(storage,new[]{"المجلد / التصنيف","الحجم"},new[]{650,150});
            s.Controls.Add(Layout(scanInfo,storage,scan,cancel));
            query.Width=310;query.RightToLeft=RightToLeft.Yes;search=Button("بحث",async delegate{await Run(true);});cancelSearch=Button("إلغاء",delegate{if(running!=null)running.Cancel();});cancelSearch.Enabled=false;
            searchInfo=Info("بحث محلي في الملفات النصية حتى 2 MB؛ لا يدعم PDF أو Word أو OCR بعد.");
            SetupList(results,new[]{"الملف المطابق","المسار"},new[]{260,600});results.DoubleClick+=delegate{OpenSelected(results,1,false);};
            q.Controls.Add(Layout(searchInfo,results,query,search,cancelSearch,Button("فتح مجلد الملف",delegate{OpenSelected(results,1,false);})));
            projectName.Width=230;SetupList(projects,new[]{"المشروع","المجلد المرتبط"},new[]{250,610});
            items=Projects.Load(db);RefreshProjects();
            p.Controls.Add(Layout(Info("يمكن ربط عدة مجلدات بالمشروع نفسه. إزالة الرابط لا تحذف الملفات."),projects,projectName,Button("ربط المسار بالمشروع",delegate{AddProject();}),Button("فتح المجلد",delegate{OpenSelected(projects,1,true);}),Button("إزالة الرابط",delegate{RemoveProject();})));
            projects.DoubleClick+=delegate{OpenSelected(projects,1,true);};
            FormClosing+=delegate{if(running!=null)running.Cancel();};
        }
        TabPage Page(TabControl t,string title){var p=new TabPage(title){BackColor=panel,ForeColor=ink,Padding=new Padding(12)};t.TabPages.Add(p);return p;}
        Label Info(string text){return new Label{Text=text,AutoEllipsis=true,Dock=DockStyle.Fill,ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft};}
        Button Button(string text,EventHandler click){var b=new Button{Text=text,AutoSize=true,Height=38,MinimumSize=new Size(88,36),BackColor=accent,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};b.FlatAppearance.BorderSize=0;b.Click+=click;return b;}
        Control Layout(Label info,ListView list,params Control[] buttons){
            var t=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};t.RowStyles.Add(new RowStyle(SizeType.Absolute,52));t.RowStyles.Add(new RowStyle(SizeType.Absolute,48));t.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.RightToLeft};flow.Controls.AddRange(buttons);t.Controls.Add(flow,0,0);t.Controls.Add(info,0,1);t.Controls.Add(list,0,2);return t;
        }
        void SetupList(ListView v,string[] heads,int[] widths){v.Dock=DockStyle.Fill;v.View=View.Details;v.FullRowSelect=true;v.MultiSelect=false;v.BackColor=bg;v.ForeColor=ink;v.RightToLeft=RightToLeft.Yes;v.RightToLeftLayout=true;for(int i=0;i<heads.Length;i++)v.Columns.Add(heads[i],widths[i]);}
        void Choose(){using(var d=new FolderBrowserDialog()){if(Directory.Exists(root.Text))d.SelectedPath=root.Text;if(d.ShowDialog(this)==DialogResult.OK)root.Text=d.SelectedPath;}}
        async Task Run(bool find){
            if(running!=null)return;
            if(find&&String.IsNullOrWhiteSpace(query.Text)){MessageBox.Show("أدخل نص البحث");return;}
            string path=root.Text.Trim(),term=find?query.Text:"";Label status=find?searchInfo:scanInfo;ListView view=find?results:storage;
            view.Items.Clear();running=new CancellationTokenSource();var ct=running.Token;scan.Enabled=search.Enabled=false;cancel.Enabled=cancelSearch.Enabled=true;
            var progress=new Progress<int>(n=>{if(!IsDisposed)status.Text="جاري الفحص: "+n+" عنصر";});
            try{
                var result=await Task.Run(()=>Engine.Scan(path,term,ct,n=>((IProgress<int>)progress).Report(n)),ct);
                if(IsDisposed)return;
                view.BeginUpdate();
                try {
                    if(find){foreach(var m in result.Matches)view.Items.Add(new ListViewItem(new[]{Path.GetFileName(m),m}));}
                    else {
                        foreach(var g in result.Groups.OrderByDescending(x=>x.Value).Take(500))view.Items.Add(new ListViewItem(new[]{g.Key,Engine.Size(g.Value)}));
                        foreach(var g in result.Categories.OrderByDescending(x=>x.Value))view.Items.Add(new ListViewItem(new[]{"[تصنيف] "+g.Key,Engine.Size(g.Value)}));
                    }
                } finally {view.EndUpdate();}
                status.Text=(result.Limited?"نتيجة جزئية (حد الفحص): ":"اكتمل الفحص: ")+result.Files+" ملف | "+Engine.Size(result.Bytes)+" | تعذر/تجاوز: "+result.Skipped+(find?" | مطابق: "+(result.Matches.Count+result.ExtraMatches)+" | خارج نطاق النصوص: "+result.SearchSkipped:" | يعرض أكبر 500 مجموعة");
            }catch(OperationCanceledException){if(!IsDisposed)status.Text="تم إلغاء الفحص؛ لم تعدل الملفات.";}
            catch(Exception e){if(!IsDisposed)status.Text="تعذر الفحص: "+e.Message;}
            finally{running.Dispose();running=null;if(!IsDisposed){scan.Enabled=search.Enabled=true;cancel.Enabled=cancelSearch.Enabled=false;}}
        }
        void RefreshProjects(){projects.Items.Clear();foreach(var item in items)projects.Items.Add(new ListViewItem(new[]{item.Name,item.Path}));}
        void AddProject(){
            string name=projectName.Text.Trim();if(name.Length==0||!Directory.Exists(root.Text)){MessageBox.Show("اكتب اسم المشروع واختر مجلدًا موجودًا.");return;}
            try{string path=Path.GetFullPath(root.Text);if(items.Any(x=>String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)&&String.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)))return;
                var updated=new List<ProjectItem>(items);updated.Add(new ProjectItem(name,path));Projects.Save(db,updated);items=updated;RefreshProjects();
            }catch(Exception e){MessageBox.Show(e.Message);}
        }
        void RemoveProject(){if(projects.SelectedIndices.Count==0)return;if(MessageBox.Show("إزالة الرابط فقط دون حذف المجلد؟","تأكيد",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{var updated=new List<ProjectItem>(items);updated.RemoveAt(projects.SelectedIndices[0]);Projects.Save(db,updated);items=updated;RefreshProjects();}catch(Exception e){MessageBox.Show(e.Message);}
        }
        void OpenSelected(ListView v,int col,bool folder){if(v.SelectedItems.Count==0)return;string path=v.SelectedItems[0].SubItems[col].Text;if(!folder)path=Path.GetDirectoryName(path);
            if(!Directory.Exists(path)){MessageBox.Show("المجلد غير متاح");return;}
            try{string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"rustyfiles.exe");if(!File.Exists(exe))throw new FileNotFoundException("RustyFiles not found",exe);
                // Launch only the bundled file manager, never the content of a search result.
                Process.Start(new ProcessStartInfo(exe,"\""+path.TrimEnd('\\')+(path.Length==3?"\\\\":"")+"\""){UseShellExecute=false});
            }catch(Exception e){MessageBox.Show(e.Message);}
        }
    }
    static class Program {
        [STAThread] public static int Main(string[] args) {
            if(args.Length==1&&args[0]=="--self-test")return Test();
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WorkspaceForm(args.Length>0?args[0]:""));return 0;
        }
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        static int Test(){
            string d=Path.Combine(Path.GetTempPath(),"algifri-test-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(Path.Combine(d,"one"));Directory.CreateDirectory(Path.Combine(d,"two"));
                File.WriteAllText(Path.Combine(d,"one","عربي.txt"),"فاتورة اختبار",new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(d,"two","test.txt"),"invoice",new UTF8Encoding(false));
                File.WriteAllBytes(Path.Combine(d,"two","pic.png"),new byte[]{1,2,3});
                var r=Engine.Scan(d,"فاتورة",CancellationToken.None,null);Check(r.Files==3&&r.Groups.Count==2&&r.Matches.Count==1,"recursive Arabic search");Check(r.SearchSkipped==1&&r.Bytes==Directory.GetFiles(d,"*",SearchOption.AllDirectories).Sum(x=>new FileInfo(x).Length),"size/category");
                Check(r.Categories["صور"]==3,"category");var c=new CancellationTokenSource();c.Cancel();bool cancelled=false;try{Engine.Scan(d,"",c.Token,null);}catch(OperationCanceledException){cancelled=true;}Check(cancelled,"cancel");
                string db=Path.Combine(d,"projects.tsv");var items=new List<ProjectItem>{new ProjectItem("مشروع",Path.Combine(d,"one")),new ProjectItem("مشروع",Path.Combine(d,"two"))};Projects.Save(db,items);Check(Projects.Load(db).Count==2&&Projects.Load(db)[0].Name=="مشروع","project roundtrip");items.RemoveAt(0);Projects.Save(db,items);Check(Projects.Load(db).Count==1&&Directory.Exists(Path.Combine(d,"one")),"unlink not delete");
                Check(File.Exists(Path.Combine(d,"one","عربي.txt")),"read only");Console.WriteLine("All workspace tests passed.");return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}finally{Directory.Delete(d,true);}
        }
    }
}
