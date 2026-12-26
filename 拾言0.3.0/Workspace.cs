using System.Diagnostics;
namespace Shiyan {
static class Workspace {
 public const string WechatHome="https://mp.weixin.qq.com/";
 public const string RedNotePublish="https://creator.xiaohongshu.com/publish/publish";
 public static void OpenCreator(bool redNote){
  var address=redNote?RedNotePublish:WechatHome;
  Process.Start(new ProcessStartInfo(address){UseShellExecute=true});
 }
}
}
