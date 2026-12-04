@echo off
setlocal

:: ─────────────────────────────────────────────────────────────────────────────
:: BuildOnly.bat — packages the MSI from already-built DLLs.
::
:: Run Build.bat first to compile the plugin DLLs for all Revit versions.
:: This script only runs candle + light — it never touches the C# project,
:: so Rider's project.assets.json is left undisturbed.
::
:: Prerequisites:
::   • WiX Toolset v3.14 installed  (https://wixtoolset.org/releases/)
::   • DLLs already built:
::       bin\Release R24\ValorVDC_FamilyBrowser.dll
::       bin\Release R25\ValorVDC_FamilyBrowser.dll
::       bin\Release R26\ValorVDC_FamilyBrowser.dll
::       bin\Release R27\ValorVDC_FamilyBrowser.dll
::     each with FileVersion = Version.props ProductVersion + ".0" (checked below)
::
:: Output:
::   Installer\bin\Release\ValorVDC_FamilyBrowser_<version>.msi
:: ─────────────────────────────────────────────────────────────────────────────

:: Locate the repo root (one level up from this script's directory)
set "SCRIPT_DIR=%~dp0"
set "REPO_ROOT=%SCRIPT_DIR%.."
pushd "%REPO_ROOT%"

:: ── 1. Locate WiX candle / light ────────────────────────────────────────────
set "WIX_BIN=%WIX%bin"
if not exist "%WIX_BIN%\candle.exe" (
    set "WIX_BIN=%ProgramFiles(x86)%\WiX Toolset v3.14\bin"
)
if not exist "%WIX_BIN%\candle.exe" (
    echo ERROR: WiX Toolset v3.14 not found.
    echo Install from https://wixtoolset.org/releases/ or set the WIX environment variable.
    popd & exit /b 1
)
echo WiX bin: %WIX_BIN%

:: ── 2. Read the version from Version.props ─────────────────────────────────
:: Version.props is the one place the version is set: the DLLs, PackageContents.xml,
:: the MSI's ProductVersion and its file name all take it from here.
set "PRODUCT_VERSION="
for /f "usebackq delims=" %%v in (`powershell -NoProfile -Command "(Select-Xml -Path 'Version.props' -XPath '//ProductVersion' | Select-Object -First 1).Node.InnerText.Trim()"`) do set "PRODUCT_VERSION=%%v"
if not defined PRODUCT_VERSION (
    echo ERROR: No ProductVersion found in Version.props.
    popd & exit /b 1
)
:: MSI versions are three numbers (major.minor.build); Windows Installer ignores a fourth.
echo(%PRODUCT_VERSION%| findstr /r /x "[0-9][0-9]*\.[0-9][0-9]*\.[0-9][0-9]*" >nul || (
    echo ERROR: Version.props has "%PRODUCT_VERSION%". Use three numbers, e.g. 1.1.2.
    popd & exit /b 1
)
echo.
echo Product version: %PRODUCT_VERSION%  ^(from Version.props^)

:: ── 3. Verify output DLLs exist and were built at this version ──────────────
:: Catches bumping Version.props without rebuilding every configuration: the MSI
:: would say the new version but install old DLLs (this shipped 1.1.0 binaries
:: for Revit 2025-2027 inside the 1.1.1 MSI).
echo.
echo Verifying output DLLs...
for %%V in (R24 R25 R26 R27) do (
    if not exist "bin\Release %%V\ValorVDC_FamilyBrowser.dll" (
        echo ERROR: bin\Release %%V\ValorVDC_FamilyBrowser.dll not found.
        echo        Run Build.bat first to compile plugin DLLs for all Revit versions.
        popd & exit /b 1
    )
    for /f "usebackq delims=" %%f in (`powershell -NoProfile -Command "(Get-Item 'bin\Release %%V\ValorVDC_FamilyBrowser.dll').VersionInfo.FileVersion"`) do (
        if not "%%f"=="%PRODUCT_VERSION%.0" (
            echo ERROR: bin\Release %%V\ValorVDC_FamilyBrowser.dll is version %%f, Version.props says %PRODUCT_VERSION%.
            echo        Rebuild "Release %%V" ^(Build.bat or Rider^) so the DLL carries the new version.
            popd & exit /b 1
        )
    )
    echo   bin\Release %%V\ValorVDC_FamilyBrowser.dll  %PRODUCT_VERSION%  OK
)

:: ── 3b. Stamp the version into PackageContents.xml ──────────────────────────
:: The bundle manifest carries its own AppVersion / FriendlyVersion / ComponentEntry Version.
:: Only those attribute values are replaced: the rest of the file is left byte-for-byte as is
:: (no BOM, same line endings), so git only shows a change when the version really changed.
echo.
echo Stamping PackageContents.xml with version %PRODUCT_VERSION%...
powershell -NoProfile -Command ^
    "$ErrorActionPreference = 'Stop';" ^
    "$p = Join-Path '%SCRIPT_DIR%' 'PackageContents.xml';" ^
    "$q = [char]34;" ^
    "$text = [IO.File]::ReadAllText($p);" ^
    "$new = $text -creplace '(?<=\s)(AppVersion|FriendlyVersion|Version)=\x22[^\x22]*\x22', ('$1=' + $q + '%PRODUCT_VERSION%' + $q);" ^
    "if ($new -ne $text) { [IO.File]::WriteAllText($p, $new, (New-Object Text.UTF8Encoding $false)) }"
if errorlevel 1 (
    echo ERROR: Failed to update PackageContents.xml version.
    popd & exit /b 1
)

:: ── 4. Build the MSI ────────────────────────────────────────────────────────
echo.
echo Building MSI...

pushd "%SCRIPT_DIR%"

set "OBJ_DIR=obj\Release"
set "OUT_DIR=bin\Release"
if not exist "%OBJ_DIR%" mkdir "%OBJ_DIR%"
if not exist "%OUT_DIR%" mkdir "%OUT_DIR%"

:: Compile WiX source
"%WIX_BIN%\candle.exe" ^
    Product.wxs ^
    -dProductVersion=%PRODUCT_VERSION% ^
    -ext "%WIX_BIN%\WixUIExtension.dll" ^
    -ext "%WIX_BIN%\WixUtilExtension.dll" ^
    -out "%OBJ_DIR%\\" ^
    -nologo

if errorlevel 1 (
    echo ERROR: WiX candle failed.
    popd & popd & exit /b 1
)

:: Link
"%WIX_BIN%\light.exe" ^
    "%OBJ_DIR%\Product.wixobj" ^
    -ext "%WIX_BIN%\WixUIExtension.dll" ^
    -ext "%WIX_BIN%\WixUtilExtension.dll" ^
    -out "%OUT_DIR%\ValorVDC_FamilyBrowser_%PRODUCT_VERSION%.msi" ^
    -nologo

if errorlevel 1 (
    echo ERROR: WiX light failed.
    popd & popd & exit /b 1
)

echo.
echo ──────────────────────────────────────────────────────────────────────────
echo  SUCCESS
echo  MSI: Installer\%OUT_DIR%\ValorVDC_FamilyBrowser_%PRODUCT_VERSION%.msi
echo ──────────────────────────────────────────────────────────────────────────

popd & popd
endlocal
