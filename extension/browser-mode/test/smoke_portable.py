"""Opt-in Windows end-to-end native test. Use an authorized public video and an empty output directory."""
import argparse
import hashlib
import http.client
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import winreg

parser = argparse.ArgumentParser()
parser.add_argument("id")
parser.add_argument("height", type=int)
parser.add_argument("output", type=Path)
args = parser.parse_args()
assert re.fullmatch(r"[\w-]{11}", args.id, re.ASCII)
target = Path(os.environ["LOCALAPPDATA"]) / "idmLiteVideo"
host = "com.idmlite.video.portable"
with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Google\Chrome\NativeMessagingHosts" + "\\" + host,
                     0,winreg.KEY_READ | winreg.KEY_WOW64_32KEY) as key:
    manifest_path = Path(winreg.QueryValueEx(key, "")[0])
assert manifest_path == target / "yerel" / (host + ".json")
manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
assert Path(manifest["path"]) == target / "yerel" / "baslat.cmd"
origin, = manifest["allowed_origins"]
assert re.fullmatch(r"chrome-extension://[a-p]{32}/",origin)
args.output.mkdir(parents=True,exist_ok=False)
os.environ["PATH"] = os.environ["SystemRoot"] + r"\System32;" + os.environ["SystemRoot"]
assert all(shutil.which(tool) is None for tool in ["python","yt-dlp","ffmpeg","ffprobe"])
data = json.dumps(dict(id=args.id,height=args.height)).encode()
with subprocess.Popen([manifest["path"], origin, "--parent-window=0"], cwd=target / "yerel",
                      stdin=subprocess.PIPE, stdout=subprocess.PIPE) as p:
    p.stdin.write(struct.pack("<I",len(data))+data)
    p.stdin.close()
    saved = False
    while True:
        prefix = p.stdout.read(4)
        if not prefix:
            break
        size, = struct.unpack("<I",prefix)
        assert 0 < size < 65536
        reply = json.loads(p.stdout.read(size))
        print(reply["state"], reply.get("message",""), flush=True)
        if reply["state"] == "ready":
            assert reply["ext"] in ["mp4","mkv","webm"] and reply["height"] >= args.height and reply["channels"]
            output = args.output / ("proof." + reply["ext"])
            conn = http.client.HTTPConnection("127.0.0.1", reply.pop("port"), timeout=45)
            conn.request("GET","/" + reply.pop("token"),headers={"Origin":origin.rstrip("/")})
            with conn.getresponse() as response, output.open("xb") as out:
                assert response.status == 200
                shutil.copyfileobj(response,out)
            conn.close()
            with output.open("rb") as f:
                assert hashlib.file_digest(f,"sha256").hexdigest() == reply["sha256"]
            assert output.stat().st_size == reply["bytes"]
            print(json.dumps(reply,ensure_ascii=False),flush=True)
            (args.output / "result.json").write_text(json.dumps(reply,indent=2),encoding="utf-8")
            saved = True
    assert p.wait(timeout=20)==0 and saved
subprocess.run([target/"tools"/"ffmpeg.exe","-v","error","-xerror","-i",output,
                "-map","0:v:0","-map","0:a:0","-f","null","-"],check=True)
print("Verified complete video and audio")
