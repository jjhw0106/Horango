#!/usr/bin/env python3
"""PC 빌드를 설치 파일 하나(Horango_Setup_<버전>.exe)로 묶는다 — 새 프로그램 설치 없이 Windows 기본 도구(IExpress·tar)만 쓴다.

  python3 tools/make_installer.py v0.8.7 [--build unity/Build/Windows] [--out unity/Build/installer]

설치 파일을 실행하면: 압축 풀기 → %LOCALAPPDATA%\\Programs\\Horango 에 설치 → 바탕 화면 바로 가기 → 게임 실행.
관리자 권한이 필요 없다. 지우기는 설치 폴더의 uninstall.cmd (저장 파일은 남는다).
"""
import argparse, os, shutil, subprocess, sys, zipfile

SKIP = ("_BurstDebugInformation_DoNotShip", "_BackUpThisFolder_ButDontShipItWithYourGame")


def win(p):
    return subprocess.run(["wslpath", "-w", os.path.abspath(p)], capture_output=True, text=True, check=True).stdout.strip()


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("version")
    ap.add_argument("--build", default="unity/Build/Windows"); ap.add_argument("--out", default="unity/Build/installer")
    a = ap.parse_args()
    here = os.path.dirname(os.path.abspath(__file__))
    if not os.path.exists(os.path.join(a.build, "Horango.exe")): sys.exit("빌드가 없습니다: " + a.build)
    os.makedirs(a.out, exist_ok=True)
    # IExpress는 경로에 공백이 있으면 실패한다 → Windows 임시 폴더에서 만들고 결과만 옮긴다
    wtemp = subprocess.run(["cmd.exe", "/c", "echo %TEMP%"], capture_output=True, text=True, cwd="/mnt/c").stdout.strip()
    stage = os.path.join(subprocess.run(["wslpath", wtemp], capture_output=True, text=True, check=True).stdout.strip(), "horango_inst")
    shutil.rmtree(stage, ignore_errors=True); os.makedirs(stage)
    final = os.path.join(a.out, f"Horango_Setup_{a.version}.exe"); a.out = stage
    z = os.path.join(a.out, "game.zip"); n = raw = 0
    with zipfile.ZipFile(z, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for root, dirs, files in os.walk(a.build):
            dirs[:] = [d for d in dirs if not d.endswith(SKIP)]
            for f in files:
                p = os.path.join(root, f); zf.write(p, os.path.relpath(p, a.build)); n += 1; raw += os.path.getsize(p)
    for f in ("install.cmd", "uninstall.cmd"):
        open(os.path.join(a.out, f), "wb").write(open(os.path.join(here, "installer", f), "rb").read())
    target = os.path.join(a.out, f"Horango_Setup_{a.version}.exe")
    if os.path.exists(target): os.remove(target)
    src = win(a.out) + "\\"
    sed = f"""[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=0
UseLongFileName=1
InsideCompressed=0
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName={win(a.out)}\\Horango_Setup_{a.version}.exe
FriendlyName=Horango {a.version}
AppLaunched=cmd /c install.cmd
PostInstallCmd=<None>
AdminQuietInstCmd=cmd /c install.cmd
UserQuietInstCmd=cmd /c install.cmd
SourceFiles=SourceFiles
[SourceFiles]
SourceFiles0={src}
[SourceFiles0]
game.zip=
install.cmd=
uninstall.cmd=
"""
    # 함정(한국어 Windows에서 확인): 조용한 설치 명령을 비워 두면 "<None>"을 명령으로 실행하려다 오류 창이 뜬다 → 둘 다 적는다.
    # PostInstallCmd는 영어 "<None>" 그대로여야 한다("<없음>"은 명령으로 실행됨).
    sedp = os.path.join(a.out, "horango.sed"); open(sedp, "w", encoding="cp949", newline="\r\n").write(sed)
    r = subprocess.run(["/mnt/c/Windows/System32/iexpress.exe", "/N", "/Q", win(sedp)], cwd=stage)
    if not os.path.exists(target): sys.exit(f"IExpress 실패(exit {r.returncode})")
    if os.path.exists(final): os.remove(final)
    shutil.copyfile(target, final); shutil.rmtree(stage, ignore_errors=True)
    print(f"파일 {n}개 · 원본 {raw/1e6:.0f} MB → 설치 파일 {os.path.getsize(final)/1e6:.0f} MB : {final}")


if __name__ == "__main__":
    main()
