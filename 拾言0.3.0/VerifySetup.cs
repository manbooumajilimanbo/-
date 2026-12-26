using System;
using System.IO;
using System.Reflection;
public class VerifySetup {
 [STAThread] public static void Main(string[] args){
 var assm=Assembly.LoadFile(Path.GetFullPath(args[0]));
 var app=assm.GetType("Installer");
 using(var form=(System.Windows.Forms.Form)Activator.CreateInstance(app)){
  if(form.Controls.Count<6)throw new Exception("layout");
 }
 var method=app.GetMethod("Install",BindingFlags.NonPublic|BindingFlags.Static);
 method.Invoke(null,new object[]{args[1],args[2]});
 }
}
