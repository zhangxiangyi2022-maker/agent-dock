Set fso = CreateObject("Scripting.FileSystemObject")
Set shell = CreateObject("WScript.Shell")
root = fso.GetParentFolderName(WScript.ScriptFullName)
ps1 = fso.BuildPath(root, "AgentDock.ps1")

extra = ""
For i = 0 To WScript.Arguments.Count - 1
  arg = WScript.Arguments(i)
  If arg = "--minimized" Then extra = extra & " -Minimized"
  If arg = "--dock" Then extra = extra & " -Dock"
Next

cmd = "powershell.exe -Sta -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File """ & ps1 & """" & extra
shell.Run cmd, 0, False
