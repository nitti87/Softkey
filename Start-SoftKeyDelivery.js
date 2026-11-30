// The Windows Script Host starts without a console and hides the child at creation.
var shell = new ActiveXObject("WScript.Shell");
var files = new ActiveXObject("Scripting.FileSystemObject");
var directory = files.GetParentFolderName(WScript.ScriptFullName);
var worker = files.BuildPath(directory, "Start-SoftKeyDelivery.ps1");
var windows = files.GetSpecialFolder(0).Path;
var powershell = files.BuildPath(windows, "System32\\WindowsPowerShell\\v1.0\\powershell.exe");
var environment = shell.Environment("Process");
environment("PATH") = files.BuildPath(windows, "System32");
environment("PSModulePath") = files.BuildPath(windows, "System32\\WindowsPowerShell\\v1.0\\Modules");
environment("COR_ENABLE_PROFILING") = "0";
shell.CurrentDirectory = directory;
WScript.Quit(shell.Run('"' + powershell + '" -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "' + worker + '" -Once', 0, true));
