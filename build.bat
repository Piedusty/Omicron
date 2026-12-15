@echo off
dotnet publish Omicron.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
if errorlevel 1 exit /b 1
copy /Y omicron.ico dist\omicron.ico >nul
echo Built: dist\Omicron.exe
