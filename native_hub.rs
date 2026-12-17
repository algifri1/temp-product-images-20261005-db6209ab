//! Native, optional workspace tools on Home. No deletion or file mutation.
use super::*;
use gpui_kit::component::{WindowExt as _, input::InputState};
use std::io::Read;

const ENTRY_LIMIT: usize = 200_000;
const FILE_LIMIT: u64 = 2 * 1024 * 1024;
const MATCH_LIMIT: usize = 200;

pub(super) struct Report {
    pub paths: Vec<PathBuf>,
    pub matches: usize,
    pub visited: usize,
    pub skipped: usize,
    pub limited: bool,
    pub cancelled: bool,
}
fn decode(b: &[u8]) -> Option<String> {
    if b.starts_with(&[0xff, 0xfe]) || b.starts_with(&[0xfe, 0xff]) {
        let le = b[0] == 0xff;
        if (b.len()-2)%2 != 0 { return None; }
        let units: Vec<u16> = b[2..].chunks_exact(2).map(|x| if le {u16::from_le_bytes([x[0],x[1]])} else {u16::from_be_bytes([x[0],x[1]])}).collect();
        String::from_utf16(&units).ok()
    } else {
        std::str::from_utf8(b.strip_prefix(&[0xef,0xbb,0xbf]).unwrap_or(b)).ok().map(str::to_owned)
    }
}
fn reparse(m: &std::fs::Metadata) -> bool {
    #[cfg(windows)] {
        use std::os::windows::fs::MetadataExt;
        m.file_attributes() & 0x400 != 0
    }
    #[cfg(not(windows))] { m.file_type().is_symlink() }
}
fn search(root: &Path, query: &str, cancel: &AtomicBool) -> Result<Report,String> {
    let m=std::fs::symlink_metadata(root).map_err(|e| e.to_string())?;
    if !m.is_dir() || reparse(&m) { return Err("Choose an accessible folder, not a symbolic link.".into()); }
    let needle=query.to_lowercase();
    let mut r=Report{paths:Vec::new(),matches:0,visited:0,skipped:0,limited:false,cancelled:false};
    let mut dirs=vec![root.to_path_buf()];
    'outer: while let Some(dir)=dirs.pop() {
        if cancel.load(Ordering::Relaxed) {r.cancelled=true; break;}
        let Ok(entries)=std::fs::read_dir(dir) else {r.skipped+=1;continue};
        for e in entries {
            if cancel.load(Ordering::Relaxed) {r.cancelled=true;break 'outer;}
            if r.visited>=ENTRY_LIMIT {r.limited=true;break 'outer;}
            r.visited+=1;
            let Ok(e)=e else {r.skipped+=1;continue};
            let path=e.path();
            let Ok(m)=std::fs::symlink_metadata(&path) else {r.skipped+=1;continue};
            if reparse(&m) {r.skipped+=1;continue;}
            if m.is_dir(){dirs.push(path);continue;}
            let ext=path.extension().and_then(|s|s.to_str()).unwrap_or("").to_ascii_lowercase();
            if !m.is_file() || m.len()>FILE_LIMIT || !matches!(ext.as_str(),"txt"|"md"|"csv"|"tsv"|"log"|"json"|"xml"|"html"|"htm"|"css"|"js"|"ts"|"py"|"rs"|"cs"|"ini"|"toml"|"yaml"|"yml"|"sql"){r.skipped+=1;continue;}
            let mut bytes=Vec::new();
            let Ok(f)=std::fs::File::open(&path) else {r.skipped+=1;continue};
            if f.take(FILE_LIMIT+1).read_to_end(&mut bytes).is_err() || bytes.len() as u64>FILE_LIMIT {r.skipped+=1;continue;}
            let Some(text)=decode(&bytes) else {r.skipped+=1;continue};
            if text.to_lowercase().contains(&needle) {
                r.matches+=1;
                if r.paths.len()<MATCH_LIMIT {r.paths.push(path);}
            }
        }
    }
    r.paths.sort();
    Ok(r)
}
fn word(ar: &'static str, en: &'static str) -> &'static str {
    if crate::i18n::active().code() == "ar" {ar} else {en}
}
fn action(id: &'static str, text: &'static str, p: &Palette) -> Stateful<Div> {
    div().id(id).px_3().py_2().rounded(theme::RADIUS_SM).bg(p.tile_bg).border_1().border_color(p.border).text_sm().text_color(p.text).cursor_pointer().hover(|s|s.bg(p.tile_hover)).child(text)
}
impl FolderView {
    fn algifri_input(&mut self, project: bool, window: &mut Window, cx: &mut Context<Self>) {
        let view=cx.entity();
        let default=std::env::var("USERPROFILE").unwrap_or_default();
        let path=cx.new(|cx| InputState::new(window,cx).default_value(default).placeholder(r"C:\Users\..."));
        let term=cx.new(|cx| InputState::new(window,cx).placeholder(if project {word("اسم المشروع","Project name")} else {word("كلمة البحث","Search text")}));
        let error: Entity<Option<String>>=cx.new(|_|None);
        let initial=std::cell::Cell::new(true);
        window.open_alert_dialog(cx,move |dialog,window,cx|{
            if initial.replace(false) {term.focus_handle(cx).focus(window,cx);}
            let p=Palette::for_window(window);
            let (path_in,term_in,error_in,view)=(path.clone(),term.clone(),error.clone(),view.clone());
            dialog.title(if project {word("ربط مجلد بالمشروع","Link project folder")}else{word("البحث داخل النصوص","Search file contents")})
                .bg(p.card_bg).width(px(520.)).show_cancel(true)
                .child(v_flex().gap_3()
                    .child(word("مسار المجلد","Folder path"))
                    .child(crate::text_menu::input(&path))
                    .child(if project {word("اسم المشروع","Project name")}else{word("النص المطلوب","Search phrase")})
                    .child(crate::text_menu::input(&term))
                    .child(div().text_xs().text_color(p.text_secondary).child(if project {word("حفظ الرابط فقط، دون نقل الملفات.","Only saves a link; files stay in place.")}else{word("ملفات نصية حتى 2 MB؛ لا يشمل PDF أو Word.","Text files up to 2 MiB; excludes PDF and Word.")}))
                    .children(error.read(cx).clone().map(|e|div().text_color(rgb(0xd84949)).child(e))))
                .on_ok(move |_,_,cx|{
                    let folder=PathBuf::from(path_in.read(cx).value().trim().trim_matches('"'));
                    let value=term_in.read(cx).value().trim().to_owned();
                    if !folder.is_absolute()||value.is_empty()||value.len()>1024 {
                        error_in.update(cx,|e,cx|{*e=Some(word("أدخل مساراً مطلقاً ونصاً صالحاً.","Enter an absolute path and valid text.").into());cx.notify();});cx.refresh_windows();return false;
                    }
                    if project {
                        crate::settings::update(cx,|s|{
                            if !s.algifri_projects.iter().any(|(n,p)|n==&value&&p==&folder) {
                                s.algifri_projects.push((value,folder));
                            }
                        });
                    } else {
                        view.update(cx,|v,cx|v.algifri_start_search(folder,value,cx));
                    }
                    true
                })
        });
    }
    fn algifri_start_search(&mut self,root:PathBuf,query:String,cx:&mut Context<Self>){
        if self.algifri_cancel.is_some(){return;}
        let cancel=Arc::new(AtomicBool::new(false));self.algifri_cancel=Some(cancel.clone());self.algifri_report=None;
        let (send,recv)=futures::channel::oneshot::channel();
        std::thread::spawn(move ||{let _=send.send(search(&root,&query,&cancel));});
        cx.spawn(async move |this,cx|{
            let result=recv.await.unwrap_or_else(|_|Err("Search worker stopped".into()));
            let _=this.update(cx,|v,cx|{v.algifri_cancel=None;v.algifri_report=Some(result);cx.notify();});
        }).detach();
        cx.notify();
    }
    pub(super) fn render_algifri_hub(&self,p:&Palette,avail:f32,drives:&[rf_win::Drive],cx:&mut Context<Self>)->AnyElement{
        let projects=cx.global::<crate::settings::Settings>().algifri_projects.clone();
        let local:Vec<_>=drives.iter().filter(|d|matches!(d.kind,rf_win::DriveKind::Fixed|rf_win::DriveKind::Removable)&&d.total>0).collect();
        let free:u64=local.iter().map(|d|d.free).sum();
        let mut cards=div().grid().grid_cols(if avail<550.{1}else{3}).gap_3();
        for (idx,icon,title,subtitle,metric) in [
            (1u8,L::ChartPie,word("إدارة التخزين","Storage"),word("تحليل الأقراص واكتشاف التكرار","Disk analysis and duplicates"),format::size(free)),
            (2,L::Folder,word("مساحات المشاريع","Projects"),word("مجلدات مرتبطة دون نقلها","Linked folders, no moving"),projects.len().to_string()),
            (3,L::Search,word("البحث داخل الملفات","Content search"),word("العربية والإنجليزية في النصوص","Arabic and English text"),word("محلي","Local").to_owned())
        ]{
            let selected=self.algifri_section==idx;
            cards=cards.child(v_flex().id(("algifri-card",idx as usize)).min_w_0().p_4().gap_2().rounded(theme::RADIUS).bg(p.tile_bg).border_1().border_color(if selected{p.accent}else{p.border}).cursor_pointer().hover(|s|s.bg(p.tile_hover))
                .child(h_flex().items_center().justify_between().gap_2().child(Icon::new(icon).size(px(24.)).text_color(p.accent)).child(div().text_xs().text_color(p.text_secondary).child(metric)))
                .child(div().font_weight(FontWeight::SEMIBOLD).text_color(p.text).child(title))
                .child(div().text_xs().text_color(p.text_secondary).child(subtitle))
                .on_click(cx.listener(move |v,_,_,cx|{v.algifri_section=if v.algifri_section==idx{0}else{idx};cx.notify();})));
        }
        let mut body=v_flex().gap_2();
        match self.algifri_section {
            1=>{
                body=body.child(div().text_sm().text_color(p.text_secondary).child(word("اختر قرصاً لتحليله في تبويب أصلي مع الخريطة والتكرارات.","Choose a drive for a native treemap and duplicate scan.")));
                for (i,d) in local.iter().enumerate(){
                    let root=d.root.clone();let used=d.total.saturating_sub(d.free);let fraction=(used as f32/d.total as f32).clamp(0.,1.);
                    body=body.child(h_flex().id(("algifri-drive",i)).gap_3().p_3().items_center().rounded(theme::RADIUS_SM).bg(p.tile_bg).cursor_pointer().hover(|s|s.bg(p.tile_hover))
                        .child(Icon::new(L::HardDrive).size(px(22.)).text_color(p.accent))
                        .child(v_flex().flex_1().min_w_0().gap_1().child(crate::places::drive_name(d))
                            .child(div().w_full().h(px(6.)).rounded_full().bg(p.pressed).child(div().h_full().w(relative(fraction)).rounded_full().bg(p.accent)))
                            .child(div().text_xs().text_color(p.text_secondary).child(format!("{} / {}",format::size(used),format::size(d.total)))))
                        .child(div().text_sm().text_color(p.accent).child(word("تحليل","Analyze")))
                        .on_click(cx.listener(move |_,_,_,cx|cx.emit(FolderEvent::OpenInNewTab(Location::DiskUsage(root.clone()))))));
                }
            }
            2=>{
                body=body.child(h_flex().justify_between().items_center().child(div().text_sm().text_color(p.text_secondary).child(word("روابط المشاريع المحفوظة","Saved project links")))
                    .child(action("algifri-project-add",word("+ ربط مجلد","+ Link folder"),p).on_click(cx.listener(|v,_,w,cx|v.algifri_input(true,w,cx)))));
                if projects.is_empty(){body=body.child(div().p_4().text_color(p.text_secondary).child(word("لا توجد مشاريع بعد. اربط مجلداً للبدء.","No projects yet. Link a folder to begin.")));}
                for (i,(name,path)) in projects.iter().enumerate(){
                    let open=path.clone();let remove=(name.clone(),path.clone());
                    body=body.child(h_flex().gap_3().p_3().rounded(theme::RADIUS_SM).bg(p.tile_bg).items_center()
                        .child(Icon::new(L::Folder).size(px(22.)).text_color(p.accent))
                        .child(v_flex().flex_1().min_w_0().gap_1().child(div().text_sm().font_weight(FontWeight::SEMIBOLD).child(crate::rtl::display_text(name))).child(div().text_xs().text_color(p.text_secondary).overflow_hidden().text_ellipsis().whitespace_nowrap().child(path.to_string_lossy().into_owned())))
                        .child(div().id(("algifri-open-project",i)).px_2().py_1().rounded(theme::RADIUS_SM).cursor_pointer().hover(|s|s.bg(p.hover)).text_color(p.accent).child(word("فتح","Open")).on_click(cx.listener(move |_,_,_,cx|cx.emit(FolderEvent::OpenInNewTab(Location::Path(open.clone()))))))
                        .child(div().id(("algifri-unlink-project",i)).px_2().py_1().rounded(theme::RADIUS_SM).cursor_pointer().hover(|s|s.bg(p.hover)).text_color(p.text_secondary).child(word("إزالة الرابط","Unlink")).on_click(cx.listener(move |_,_,_,cx|crate::settings::update(cx,|s|s.algifri_projects.retain(|x|x!=&remove))))));
                }
            }
            3=>{
                body=body.child(h_flex().gap_2().items_center().justify_between().child(div().text_sm().text_color(p.text_secondary).child(word("بحث محلي للقراءة فقط؛ حتى 200 ألف عنصر.","Read-only local search, up to 200,000 entries.")))
                    .child(if let Some(cancel)=self.algifri_cancel.clone(){
                        action("algifri-cancel",word("إلغاء","Cancel"),p).on_click(move |_,_,_|cancel.store(true,Ordering::Relaxed))
                    }else{action("algifri-search",word("بحث جديد","New search"),p).on_click(cx.listener(|v,_,w,cx|v.algifri_input(false,w,cx)))}));
                if self.algifri_cancel.is_some(){body=body.child(div().p_3().text_color(p.accent).child(word("جاري الفحص في الخلفية…","Scanning in the background…")));}
                match self.algifri_report.as_ref(){
                    Some(Ok(r))=>{
                        body=body.child(div().text_sm().text_color(p.text_secondary).child(format!("{}: {} | {}: {} | {}: {}{}",word("مطابق","Matches"),r.matches,word("عناصر","Entries"),r.visited,word("تجاوز","Skipped"),r.skipped,if r.cancelled||r.limited{word(" | نتائج جزئية"," | Partial results")}else{""})));
                        if r.matches>r.paths.len(){body=body.child(div().text_xs().text_color(p.text_secondary).child(word("يعرض أول 200 نتيجة فقط.","First 200 matches shown.")));}
                        for (i,path) in r.paths.iter().enumerate(){
                            let target=path.clone();
                            body=body.child(h_flex().id(("algifri-match",i)).p_2().gap_3().items_center().rounded(theme::RADIUS_SM).hover(|s|s.bg(p.hover)).cursor_pointer()
                                .child(Icon::new(L::Folder).size(px(16.)).text_color(p.accent))
                                .child(v_flex().flex_1().min_w_0().child(div().text_sm().child(path.file_name().unwrap_or_default().to_string_lossy().into_owned())).child(div().text_xs().text_color(p.text_secondary).overflow_hidden().text_ellipsis().whitespace_nowrap().child(path.to_string_lossy().into_owned())))
                                .on_click(cx.listener(move |v,_,_,cx|v.show_location(&target,cx))));
                        }
                    }
                    Some(Err(e))=>body=body.child(div().text_sm().text_color(p.text_secondary).child(e.clone())),
                    None=>{}
                }
            }
            _=>{}
        }
        v_flex().gap_3().p_4().rounded(theme::RADIUS).bg(p.card_bg).border_1().border_color(p.border)
            .child(h_flex().gap_3().items_center().justify_between()
                .child(v_flex().gap_1().child(div().text_xl().font_weight(FontWeight::SEMIBOLD).text_color(p.text).child("ALGIFRI Workspace")).child(div().text_sm().text_color(p.text_secondary).child(word("مركز إدارة الملفات والمشاريع","Your files and projects, together"))))
                .child(div().px_2().py_1().rounded(theme::RADIUS_SM).bg(p.tile_bg).text_xs().text_color(p.accent).child(format!("V{}", include_str!("../algifri_version.txt")))))
            .child(cards).when(self.algifri_section!=0,|d|d.child(body)).into_any_element()
    }
}
#[cfg(test)]
mod tests{
    use super::search;
    use std::sync::atomic::{AtomicBool, Ordering};
    #[test]
    fn native_search_matches_arabic_and_utf16(){
        let root=std::env::temp_dir().join(format!("algifri-native-{}",std::process::id()));
        let _=std::fs::remove_dir_all(&root);
        std::fs::create_dir_all(root.join("sub")).unwrap();
        std::fs::write(root.join("a.txt"),"فاتورة اختبار").unwrap();
        let mut bytes=vec![0xff,0xfe];for c in "فاتورة أخرى".encode_utf16(){bytes.extend(c.to_le_bytes());}
        std::fs::write(root.join("sub/b.txt"),bytes).unwrap();
        std::fs::write(root.join("skip.pdf"),"فاتورة").unwrap();
        let token=AtomicBool::new(false);let r=search(&root,"فاتورة",&token).unwrap();
        assert_eq!(r.matches,2);assert_eq!(r.skipped,1);assert!(root.join("a.txt").exists());
        token.store(true,Ordering::Relaxed);assert!(search(&root,"فاتورة",&token).unwrap().cancelled);
        std::fs::remove_dir_all(root).unwrap();
    }
}
