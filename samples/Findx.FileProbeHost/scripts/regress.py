#!/usr/bin/env python3
"""Findx 文件服务端到端回归（探针宿主 8899）"""
import base64, hashlib, hmac, json, os, struct, time, uuid, urllib.request, urllib.error, zlib

BASE = "http://127.0.0.1:8899"
SECRET = b"probe0123456789abcdef0123456789abcdef"

def token():
    now = int(time.time())
    payload = {"iss":"findx","aud":"findx","sub":"1","user_id":"1","user_name":"probe","name":"probe",
               "role":"admin","tenant_id":"1","org_id":"1","iat":now,"nbf":now-5,"exp":now+3600}
    b64 = lambda b: base64.urlsafe_b64encode(b).rstrip(b"=")
    h = b64(json.dumps({"alg":"HS256","typ":"JWT"}, separators=(",",":")).encode())
    p = b64(json.dumps(payload, separators=(",",":")).encode())
    s = b64(hmac.new(SECRET, h + b"." + p, hashlib.sha256).digest())
    return (h + b"." + p + b"." + s).decode()

TOKEN = token()

def multipart(fields, files):
    b = "----probe" + uuid.uuid4().hex
    out = b""
    for k, v in fields.items():
        out += f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n{v}\r\n".encode()
    for k, (name, data, ctype) in files.items():
        out += f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"; filename=\"{name}\"\r\nContent-Type: {ctype}\r\n\r\n".encode() + data + b"\r\n"
    out += f"--{b}--\r\n".encode()
    return out, f"multipart/form-data; boundary={b}"

def req(method, path, data=None, ctype=None, auth=True, extra=None, as_bytes=False, range_hdr=None, inm=None):
    url = path if path.startswith("http") else BASE + path
    headers = {}
    if auth: headers["Authorization"] = "Bearer " + TOKEN
    if ctype: headers["Content-Type"] = ctype
    if range_hdr: headers["Range"] = range_hdr
    if inm: headers["If-None-Match"] = inm
    if extra: headers.update(extra)
    r = urllib.request.Request(url, data=data, headers=headers, method=method)
    try:
        resp = urllib.request.urlopen(r, timeout=120)
        body = resp.read()
        return resp.status, dict(resp.headers), body
    except urllib.error.HTTPError as e:
        return e.code, dict(e.headers), e.read()

def png1x1():
    raw = b"\x00\xff\x00\x00"
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 1, 1, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")

results = []
def check(name, cond, detail=""):
    results.append((name, bool(cond), detail))
    print(("PASS " if cond else "FAIL ") + name + (("  | " + detail) if detail else ""))

def upload(name, data, ctype, extra_fields=None):
    payload, ct = multipart(dict({"fileType": "1"}, **(extra_fields or {})), {"file": (name, data, ctype)})
    code, hd, body = req("POST", "/api/system/file/upload", payload, ct)
    return code, json.loads(body) if body else {}

# 1) 小图上传
code, r = upload("regress.png", png1x1(), "image/png")
d = r.get("data") or {}
check("上传小图 200/0000", code == 200 and r.get("code") == "0000", f"http {code} {r.get('code')}")
check("fileId 为字符串", isinstance(d.get("fileId"), str), type(d.get("fileId")).__name__)
check("path 键格式", isinstance(d.get("path"), str) and d["path"].startswith("storage/default/") and d["path"].endswith(".png"), d.get("path"))
check("url 绝对地址", str(d.get("url", "")).startswith("http://") and "\\" not in str(d.get("url")), d.get("url"))
check("thumbnail 有值", bool(d.get("thumbnail")), d.get("thumbnail"))
check("size 为字符串", isinstance(d.get("size"), str), type(d.get("size")).__name__)

fid = d.get("fileId"); url = d.get("url"); thumb = d.get("thumbnail"); dl = d.get("downloadUrl")

# 2) 预览 + 缓存
code, hd, body = req("GET", url, auth=False)
check("preview 200", code == 200, f"http {code} {hd.get('Content-Type')}")
check("preview 缓存头", "immutable" in (hd.get("Cache-Control") or ""), hd.get("Cache-Control"))
etag = hd.get("ETag")
code, _, _ = req("GET", url, auth=False, inm=etag)
check("preview If-None-Match 304", code == 304, f"http {code}")

# 3) 缩略图
code, hd, body = req("GET", thumb + "?width=200", auth=False)
check("thumbnail 200", code == 200 and hd.get("Content-Type") == "image/png", f"http {code}")
tetag = hd.get("ETag")
code, _, _ = req("GET", thumb + "?width=200", auth=False, inm=tetag)
check("thumbnail 304", code == 304, f"http {code}")

# 4) 按 ID 下载
code, _, _ = req("GET", dl, auth=False)
check("下载无令牌 401", code == 401, f"http {code}")
code, hd, _ = req("GET", dl)
check("下载带令牌 200", code == 200, f"http {code}")
check("下载 attachment", "attachment" in (hd.get("Content-Disposition") or ""), hd.get("Content-Disposition"))
code, hd, _ = req("GET", dl, range_hdr="bytes=0-9")
check("Range 206", code == 206, f"http {code}")

code, hd, _ = req("GET", f"/api/system/file/{fid}")
fetag = hd.get("ETag")
code, _, _ = req("GET", f"/api/system/file/{fid}", inm=fetag)
check("按ID ETag 304", code == 304, f"http {code}")

# 5) 非图片
code, r = upload("regress.txt", b"hello findx storage\n", "text/plain")
d2 = r.get("data") or {}
check("txt 上传成功", code == 200 and r.get("code") == "0000", str(r.get("code")))
check("txt 无 thumbnail 字段", "thumbnail" not in d2, str(d2.get("thumbnail")))

# 6) base64（multipart）
b64data = base64.b64encode(b"base64 probe content").decode()
fields = {"Base64": "data:text/plain;base64," + b64data, "FileName": "regress-b64.txt", "FileType": "1"}
payload, ct = multipart(fields, {})
code, hd, body = req("POST", "/api/system/file/upload/base64", payload, ct)
r = json.loads(body)
check("base64 上传成功", code == 200 and r.get("code") == "0000", str(r.get("msg")))

# 7) 路径穿越
for p in ("appsettings.json", "../appsettings.json", "storage/../../appsettings.json", "%2e%2e/appsettings.json"):
    code, _, _ = req("GET", "/api/system/file/preview/" + p, auth=False)
    check("穿越拦截 " + p, code == 404, f"http {code}")

# 8) 分页
code, _, body = req("GET", "/api/system/file/page?pageNo=1&pageSize=3")
r = json.loads(body)
rows = r.get("data", {}).get("rows", [])
check("分页 pageNo/pageSize", r.get("data", {}).get("pageNo") == 1 and len(rows) > 0 and len(rows) <= 3, str(len(rows)))
check("列表含 size 字节字段", "size" in (rows or [{}])[0], "size")

# 9) 超限（默认 50MB，用 51MB 稀疏内容）
big = b"0" * (51 * 1024 * 1024)
code, r = upload("over-limit.bin", big, "application/octet-stream")
check("超限 4401", r.get("code") == "4401" and "50M" in str(r.get("msg")), str(r.get("msg")))

# 10) 孤儿扫描
code, _, body = req("GET", "/api/system/file-ops/orphan/scan")
r = json.loads(body)
d3 = r.get("data") or {}
check("孤儿扫描 0000", r.get("code") == "0000", str(r.get("code")))
check("孤儿扫描无候选", d3.get("candidates") == 0, f"total={d3.get('total')} candidates={d3.get('candidates')}")

print("\n==== 回归汇总 ====")
passed = sum(1 for _, ok, _ in results if ok)
print(f"{passed}/{len(results)} 通过")
for n, ok, det in results:
    if not ok:
        print("FAILED:", n, det)
raise SystemExit(0 if passed == len(results) else 1)
