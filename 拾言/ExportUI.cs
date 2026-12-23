using System;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Shiyan {
partial class Studio {
 bool exporting;
 string resultFolder, resultZip;
 void BindExports(){
  B("Export").Click+=async(s,e)=>await ExportAll();
  B("Folder").Click+=(s,e)=>OpenFolder(Local.At("导出"));
  B("DismissExport").Click+=(s,e)=>Show("ExportBar",false);
  B("OpenResult").Click+=(s,e)=>OpenFolder(resultFolder);
  B("LocateZip").Click+=(s,e)=>{
   try{
    if(!File.Exists(resultZip))throw new IOException("找不到压缩包，文件可能已被移动。");
    Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+resultZip+"\""){UseShellExecute=true});
   }catch(Exception ex){Error(ex.Message+"\n"+resultZip);}
  };
  B("CopyResult").Click+=(s,e)=>{
   try{Clipboard.SetText(resultFolder);Notify("已复制文件夹路径，可粘贴到文件资源管理器的地址栏。");}
   catch{Box("ExportPath").Focus();Box("ExportPath").SelectAll();Notify("路径已选中，按 Ctrl + C 复制。");}
  };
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
  F<Border>("ExportBar").Background=Paint(warning?"#FFF0D9":"#E0F2E9");
  T("ExportState").Text=title;
  Box("ExportPath").Text=path;
  Show("ExportActions",ready||warning);
  Show("OpenResult",ready);Show("CopyResult",ready);Show("LocateZip",ready&&resultZip!=null);
 }
 void SavedPng(string file){
  resultFolder=Path.GetDirectoryName(file);resultZip=null;
  ExportStatus("✓  本页 PNG 已保存",file,true);
 }
 string SelectExportPath(Job job){
  #if CHECK
  if(testExportPath!=null)return testExportPath;
  #endif
  var save=new SaveFileDialog{Title="保存全部导出文件",Filter="ZIP 压缩包|*.zip",
   FileName=Flow.ExportTitle(job)+"-拾言.zip",DefaultExt=".zip",AddExtension=true,OverwritePrompt=true};
  return save.ShowDialog(w)==true?save.FileName:null;
 }
 async Task ExportAll(){
  if(current==null||exporting||running!=null)return;
  var job=current;
  if(!FlushCards())return;
  string destination=SelectExportPath(job);
  if(destination==null)return;
  bool overwrite=File.Exists(destination);
  exporting=true;
  B("Export").Content="导出中…";
  B("Export").IsEnabled=false;
  F<FrameworkElement>("CardArea").IsEnabled=false;
  var root=Local.At("导出");
  ExportStatus("正在整理文稿和图片…",root,false);
  Notify("正在导出，完成后可在这里打开文件夹。");
  try{
   var progress=new Progress<string>(message=>{if(exporting)T("ExportState").Text=message;});
   // Keep the output consistent even if the user opens a different result.
   var snapshot=Local.Json().Deserialize<Job>(Local.Json().Serialize(job));
   var outcome=await Task.Run(()=>Flow.ExportFiles(snapshot,progress,destination,overwrite));
   resultFolder=outcome.DirectoryPath;resultZip=outcome.ZipPath;
   int count=Directory.GetFiles(resultFolder).Length;
   string description="✓  已保存 "+count+" 个文件"+(resultZip!=null?"，ZIP 已保存到所选位置":"");
   if(outcome.Warning!="")description+="  ·  "+outcome.Warning;
   ExportStatus(description,resultZip??resultFolder,true,outcome.Warning!="");
   Notify("左下角“导出文件夹”可以查看历次导出。ZIP 包含原文，分享前请检查。");
   if(outcome.Warning!="")Error("已保存可用的文件。\n"+outcome.Warning+"\n"+resultFolder);
   #if !CHECK
   OpenFolder(resultFolder);
   #endif
  }catch(Exception ex){
   ExportStatus("未能完成导出",root,false,true);
   Error("导出失败。请检查磁盘空间和文件夹写入权限。\n"+root+"\n"+ex.Message);
  }finally{
   exporting=false;
   B("Export").Content="导出全部";B("Export").IsEnabled=running==null;
   F<FrameworkElement>("CardArea").IsEnabled=true;
  }
 }
}
}
