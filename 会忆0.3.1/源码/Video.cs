using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Shiyan {
public sealed class VideoScene{
 public string Title="",Visual="";
 public List<string> Captions=new List<string>();
}

public sealed class VideoPlan{
 public string Title="";
 public List<VideoScene> Scenes=new List<VideoScene>();

 internal string Preview(){
  var text=new StringBuilder(Title);
  for(int i=0;i<Scenes.Count;i++){
   var scene=Scenes[i];
   text.AppendLine().AppendLine().AppendLine(scene.Title);
   text.AppendLine("画面  "+scene.Visual);
   text.Append("旁白  "+string.Join("",scene.Captions));
  }
  return text.ToString();
 }
}

static class Video{
 static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
 internal const int SampleRate=24000;
 const int FramesPerSecond=25, BytesPerSample=2;
 const string Prompt=
  "为会议的指定议题写一条约 35–60 秒的中文竖屏视频脚本。只从给出的资料取材，不补人名、案例或结论；区分决定、待复核内容和设想。"+
  "第一个镜头直接说清主题，之后按问题、要点、行动等内容组织。全片 3–5 幕，每幕图上只放一句关键内容。"+
  "旁白分成 1–3 句，每句独立通顺，约 15–35 字且带自然停顿标点，避免重复画面上所有的文字。全片旁白合计约 125–210 字。"+
  "只输出 JSON 对象：{\"title\":\"视频标题\",\"scenes\":[{\"title\":\"该幕标题\",\"visual\":\"该幕画面文字\",\"captions\":[\"第一句旁白。\",\"第二句旁白。\"]}]}。";

 internal static async Task<VideoPlan> Plan(Job job,MeetingTopic topic,Deep api,CancellationToken ct){
  var redact=MeetingNotes.Anonymizer(job.MeetingPoints);
  var ids=new HashSet<int>(topic.Sections.SelectMany(section=>section.Ids));
  var data=job.MeetingPoints.Where(point=>ids.Contains(point.Id)).OrderBy(point=>point.Id)
   .Select(point=>new{
    Kind=job.Notes.Draft&&point.Kind=="决议"?"待复核的决议":
     job.Notes.Draft&&point.Kind=="任务"?"待复核的任务":point.Kind,
    Text=redact(point.Text),Scope=redact(point.Scope),Deadline=redact(point.Deadline)
   });
  var material="议题："+redact(topic.Title)+"\n\n已核对要点：\n"+Local.Json().Serialize(data);
  for(int i=0;i<2;i++){
   ct.ThrowIfCancellationRequested();
   var response=await api.Chat(i==0?Prompt:Prompt+" 请检查幕数、字幕数组和每句长度。",material,true);
   try{return Parse(response,redact);}
   catch(ArgumentException){}
   catch(FormatException){}
   catch(InvalidOperationException){}
  }
  throw new IOException("这次返回的分镜格式无法读取，请重新生成脚本。");
 }

 internal static VideoPlan Parse(string json,Func<string,string> redact){
  var plan=Local.Json().Deserialize<VideoPlan>(json);
  if(plan==null||plan.Scenes==null||plan.Scenes.Count<3||plan.Scenes.Count>5)
   throw new FormatException("分镜应当有 3 至 5 幕。");
  plan.Title=Display(plan.Title,36,redact);
  if(plan.Title=="")throw new FormatException("分镜缺少视频标题。");
  foreach(var scene in plan.Scenes){
   if(scene==null||scene.Captions==null||scene.Captions.Count<1||scene.Captions.Count>3)
    throw new FormatException("分镜缺少旁白。");
   scene.Title=Display(scene.Title,26,redact);
   scene.Visual=Display(scene.Visual,64,redact);
   scene.Captions=scene.Captions.Select(line=>Regex.Replace(redact(line),@"\s+"," ").Trim()).ToList();
   if(scene.Title==""||scene.Visual==""||scene.Captions.Any(line=>line.Length<1||line.Length>55))
    throw new FormatException("分镜文字不完整或字幕过长。");
  }
  return plan;
 }

 static string Display(string text,int limit,Func<string,string> redact){
  return Local.Cut(Regex.Replace(redact(text),@"\s+"," ").Trim(),limit);
 }

 internal static string FindEncoder(){
  var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  var folders=new[]{Local.Root,Path.Combine(local,@"Microsoft\WinGet\Links")}
   .Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator));
  foreach(var folder in folders){
   if(string.IsNullOrWhiteSpace(folder))continue;
   try{
    var path=Path.Combine(Environment.ExpandEnvironmentVariables(folder.Trim().Trim('"')),"ffmpeg.exe");
    if(Path.IsPathRooted(path)&&File.Exists(path))return Path.GetFullPath(path);
   }catch(ArgumentException){}
  }
  return "";
 }

 internal static async Task Export(VideoPlan plan,string encoder,string target,
  Func<string,Task<byte[]>> speak,Action<string> progress,CancellationToken ct){
  bool replace=File.Exists(target);
  var folder=Path.GetDirectoryName(target);
  var work=Path.Combine(folder,".huiyi-video-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(work);
  try{
   var timeline=new StringBuilder("ffconcat version 1.0\n");
   int index=0,totalFrames=0;
   string image="";
   using(var audio=File.Create(Path.Combine(work,"voice.pcm"))){
    for(int sceneIndex=0;sceneIndex<plan.Scenes.Count;sceneIndex++){
     var scene=plan.Scenes[sceneIndex];
     foreach(var caption in scene.Captions){
      ct.ThrowIfCancellationRequested();
      progress("正在合成第 "+(sceneIndex+1)+" / "+plan.Scenes.Count+" 幕旁白");
      var spoken=await speak(caption).ConfigureAwait(false);
      if(spoken==null||spoken.Length<SampleRate/5||spoken.Length%BytesPerSample!=0)
       throw new IOException("收到的旁白音频不完整，请重试。");
      image="frame-"+(++index).ToString("00",Invariant)+".png";
      File.WriteAllBytes(Path.Combine(work,image),Visuals.VideoFrame(plan.Title,scene.Title,scene.Visual,caption,sceneIndex+1,plan.Scenes.Count));
      int paddedBytes=FramesFor(spoken.Length)*SampleRate/FramesPerSecond*BytesPerSample;
      audio.Write(spoken,0,spoken.Length);
      audio.Write(new byte[paddedBytes-spoken.Length],0,paddedBytes-spoken.Length);
      int frames=paddedBytes/(SampleRate/FramesPerSecond*BytesPerSample);
      totalFrames+=frames;
      timeline.AppendLine("file "+image).AppendLine("duration "+Duration(frames));
     }
    }
   }
   timeline.AppendLine("file "+image);
   File.WriteAllText(Path.Combine(work,"frames.ffconcat"),timeline.ToString(),new UTF8Encoding(false));
   ct.ThrowIfCancellationRequested();
   progress("正在合成竖屏 MP4");
   Encode(encoder,work,totalFrames,ct);
   ct.ThrowIfCancellationRequested();
   string result=Path.Combine(work,"video.mp4");
   if(replace)File.Replace(result,target,null);else File.Move(result,target);
  }finally{
   try{Directory.Delete(work,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }

 internal static int FramesFor(int audioBytes){
  int bytesPerFrame=SampleRate/FramesPerSecond*BytesPerSample;
  int pause=SampleRate*BytesPerSample/8;
  return (audioBytes+pause+bytesPerFrame-1)/bytesPerFrame;
 }

 internal static string Duration(int frames){
  return (frames/(double)FramesPerSecond).ToString("0.00",Invariant);
 }

 internal static void Encode(string encoder,string folder,int frames,CancellationToken ct){
  var args="-nostdin -hide_banner -loglevel error -f concat -safe 1 -i frames.ffconcat "+
   "-f s16le -ar 24000 -ac 1 -i voice.pcm -vf fps=25 -c:v libx264 -pix_fmt yuv420p -preset fast "+
   "-crf 20 -c:a aac -b:a 128k -movflags +faststart -t "+Duration(frames)+" video.mp4";
  var start=new ProcessStartInfo(encoder,args){WorkingDirectory=folder,UseShellExecute=false,
   CreateNoWindow=true,RedirectStandardError=true};
  ct.ThrowIfCancellationRequested();
  using(var process=Process.Start(start)){
   using(ct.Register(()=>{
    try{if(!process.HasExited)process.Kill();}
    catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   })){
    string error=process.StandardError.ReadToEnd();
    process.WaitForExit();
    ct.ThrowIfCancellationRequested();
    string result=Path.Combine(folder,"video.mp4");
    if(process.ExitCode!=0||!File.Exists(result)||new FileInfo(result).Length==0)
     throw new IOException("MP4 合成失败。请确认 FFmpeg 支持 H.264 编码。 "+Local.Cut(error.Trim(),240));
   }
  }
 }
}
}
