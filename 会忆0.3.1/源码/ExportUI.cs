using System;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Shiyan {
partial class Studio {
 bool exporting;
 string resultFolder, resultZip;
 void BindExports(){
  B("Export").ToolTip="默认导出 Word 报告和 PNG 图片。在保存窗口的“保存类型”中也可选择纯文本或单份 Word。完整报告可能包含对话原文。";
  B("Export").Click+=async(s,e)=>await ExportAll();
  B("Folder").Click+=(s,e)=>OpenFolder(Local.At("导出"));
  B("DismissExport").Click+=(s,e)=>Show("ExportBar",false);
  B("OpenResult").Click+=(s,e)=>OpenFolder(resultFolder);
  B("LocateZip").Click+=(s,e)=>LocateExport();
  B("CopyResult").Click+=(s,e)=>{
   try{Clipboard.SetText(Box("ExportPath").Text);Notify("已复制保存路径，可粘贴到文件资源管理器的地址栏。");}
   catch{Box("ExportPath").Focus();Box("ExportPath").SelectAll();Notify("路径已选中，按 Ctrl + C 复制。");}
  };
 }
 void LocateExport(){
  try{
   if(!File.Exists(resultZip))throw new IOException("找不到导出文件，文件可能已被移动。");
   Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+resultZip+"\""){UseShellExecute=true});
  }catch(Exception ex){Error(ex.Message+"\n"+resultZip);}
 }
 void OpenFolder(string path){
  try{
   if(path==Local.At("导出"))Directory.CreateDirectory(path);
   if(!Directory.Exists(path))throw new DirectoryNotFoundException("文件夹已被移动或删除。");
   Process.Start(new ProcessStartInfo(path){UseShellExecute=true,Verb="open"});
  }catch(Exception ex){Error("无法打开文件夹。可以复制以下路径到资源管理器中查看。\n"+path+"\n"+ex.Message);}
 }
 void ExportStatus(string title,string path,bool ready,bool warning=false){
  Show("ExportBar",true);
  F<Border>("ExportBar").SetResourceReference(Border.BackgroundProperty,"PanelFill");
  T("ExportState").SetResourceReference(TextBlock.ForegroundProperty,"Ink");
  T("ExportState").Text=(warning?"注意  ·  ":"")+title;
  Box("ExportPath").Text=path;
  Show("ExportActions",ready||warning);
  B("LocateZip").Content="定位文件";
  Show("OpenResult",ready);Show("CopyResult",ready);Show("LocateZip",ready&&resultZip!=null);
 }
 void SavedPng(string file){
  resultFolder=Path.GetDirectoryName(file);resultZip=file;
  ExportStatus("✓  本页 PNG 已保存",file,true);
 }
 static string ExportPathFor(string path,ExportFormat format){
  string ext=format==ExportFormat.WordFile?".docx":".zip";
  string prior=Path.GetExtension(path);
  if(prior.Equals(".zip",StringComparison.OrdinalIgnoreCase)||prior.Equals(".docx",StringComparison.OrdinalIgnoreCase))
   return Path.ChangeExtension(path,ext);
  return path+ext;
 }
 string SelectExportPath(Job job,out ExportFormat format,out bool overwrite){
  format=ExportFormat.WordPackage;overwrite=false;
  #if CHECK
  if(testExportPath!=null){overwrite=File.Exists(testExportPath);return testExportPath;}
  #endif
  var save=new SaveFileDialog{
   Title="选择保存位置和类型 · 完整报告可能含原文，分享前请检查",
   Filter="Word 文档和 PNG 图片（压缩包）|*.zip|TXT 纯文本和 PNG 图片（压缩包）|*.zip|仅 Word 文档（内含图片）|*.docx",
   FileName=Flow.ExportTitle(job)+"-会忆",FilterIndex=1,AddExtension=false,OverwritePrompt=false
  };
  // Confirm the exact path after normalising a suffix left by a previous filter.
  while(save.ShowDialog(w)==true){
   format=save.FilterIndex==3?ExportFormat.WordFile:save.FilterIndex==2?ExportFormat.TextPackage:ExportFormat.WordPackage;
   string file=ExportPathFor(save.FileName,format);
   if(Directory.Exists(file)){Error("已有同名文件夹，请改用其他文件名。");continue;}
   overwrite=File.Exists(file);
   if(!overwrite||Yes("以下文件已经存在，确定要替换吗？\n"+file))return file;
  }
  return null;
 }
 async Task ExportAll(){
  if(current==null||exporting||running!=null)return;
  var job=current;
  if(!FlushCards())return;
  ExportFormat format;bool overwrite;
  string destination=SelectExportPath(job,out format,out overwrite);
  if(destination==null)return;
  exporting=true;
  B("Export").Content="导出中…";
  B("Export").IsEnabled=false;
  F<FrameworkElement>("CardArea").IsEnabled=false;
  ExportStatus("正在整理文稿和图片…",destination,false);
  Notify("正在导出，完成后可以定位文件。");
  try{
   var progress=new Progress<string>(message=>{if(exporting)T("ExportState").Text=message;});
   var snapshot=Local.Json().Deserialize<Job>(Local.Json().Serialize(job));
   var outcome=await Task.Run(()=>Flow.ExportFiles(snapshot,progress,destination,overwrite,format));
   resultFolder=outcome.DirectoryPath;resultZip=outcome.ZipPath;
   bool single=format==ExportFormat.WordFile;
   string description="✓  已保存 "+(format==ExportFormat.TextPackage?"TXT 纯文本":"Word 文档");
   if(outcome.ImageCount>0)description+=(single?"，内含 ":" 和 ")+outcome.ImageCount+" 张图片";
   if(!single&&resultZip!=null)description+="（ZIP）";
   ExportStatus(description,resultZip??resultFolder,true,outcome.Warning!="");
   Notify(single?"报告保存在所选位置。分享前请检查原文和隐私信息。":"“导出文件夹”可查看解压后的内容。分享前请检查原文和隐私信息。");
   if(outcome.Warning!="")Error("已保存可用的文件。\n"+outcome.Warning+"\n"+resultFolder);
   #if !CHECK
   if(!closeAfterRun){if(resultZip!=null)LocateExport();else OpenFolder(resultFolder);}
   #endif
  }catch(Exception ex){
   ExportStatus("未能完成导出",destination,false,true);
   Error("导出失败。请检查是否有同名文件打开、磁盘空间不足或文件夹不可写。\n"+destination+"\n"+ex.Message);
  }finally{
   exporting=false;
   B("Export").Content="导出全部";B("Export").IsEnabled=running==null;
   F<FrameworkElement>("CardArea").IsEnabled=true;
   if(closeAfterRun)w.Close();
  }
 }
}
}
