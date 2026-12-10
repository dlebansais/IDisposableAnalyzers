This extension installs the analyzers and code fixes in Visual Studio 2026 (version 18) for every solution, as live analysis only: use the NuGet package for builds and CI.

Debugging: start this project from Visual Studio. It opens the experimental instance with the root suffix Roslyn and the extension deployed in it.

For resetting the experimental instance, with Visual Studio closed (replace Community with your edition, and 18.0_xxxxxxxx with the folder name of your instance in %LocalAppData%\Microsoft\VisualStudio):
%comspec% /C "C:\Program Files\Microsoft Visual Studio\18\Community\VSSDK\VisualStudioIntegration\Tools\Bin\CreateExpInstance.exe" /Reset /VSInstance=18.0_xxxxxxxx /RootSuffix=Roslyn
