#!/usr/bin/env python3
"""Findx 文件服务压力测试（探针宿主 8899，连接复用）"""
import base64, hashlib, hmac, http.client, json, statistics, struct, sys, threading, time, uuid, zlib

HOST, PORT = "127.0.0.1", 8899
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
AUTH = {"Authorization": "Bearer " + TOKEN}

def png(w, h):
    raw = b"".join(b"\x00" + bytes((x + y) % 251 for x in range(w * 3)) for y in range(h))
    def chunk(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 1)) + chunk(b"IEND", b"")

SMALL = png(1, 1)
MID = png(1200, 900)  # 约 3MB 噪声图，触发压缩

def multipart(files, fields):
    b = "----load" + uuid.uuid4().hex
    out = b""
    for k, v in fields.items():
        out += f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n{v}\r\n".encode()
    for k, (name, data, ctype) in files.items():
        out += f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"; filename=\"{name}\"\r\nContent-Type: {ctype}\r\n\r\n".encode() + data + b"\r\n"
    out += f"--{b}--\r\n".encode()
    return out, f"multipart/form-data; boundary={b}"

def call(conn, method, path, body=None, headers=None):
    t0 = time.perf_counter()
    conn.request(method, path, body=body, headers=headers or {})
    resp = conn.getresponse()
    data = resp.read()
    dt = time.perf_counter() - t0
    return resp.status, dt, data

def run_scenario(name, concurrency, total, fn):
    latencies, errors, codes = [], [], {}
    lock = threading.Lock()

    def worker(n):
        conn = http.client.HTTPConnection(HOST, PORT, timeout=180)
        c_lat, c_err, c_code = [], [], {}
        for _ in range(n):
            try:
                status, dt, data = fn(conn)
                c_lat.append(dt)
                c_code[status] = c_code.get(status, 0) + 1
                if status >= 400:
                    c_err.append(status)
            except Exception as e:
                c_err.append(type(e).__name__)
            time.sleep(0)
        conn.close()
        with lock:
            latencies.extend(c_lat); errors.extend(c_err)
            for k, v in c_code.items(): codes[k] = codes.get(k, 0) + v

    per = total // concurrency
    threads = [threading.Thread(target=worker, args=(per,)) for _ in range(concurrency)]
    t0 = time.perf_counter()
    for t in threads: t.start()
    for t in threads: t.join()
    wall = time.perf_counter() - t0

    n = len(latencies)
    srt = sorted(latencies)
    def pct(p): return srt[min(len(srt) - 1, int(len(srt) * p))] * 1000 if srt else 0
    qps = n / wall if wall else 0
    print(f"{name:<22}{concurrency:>5}{n:>7}{len(errors):>7}{qps:>9.1f}{pct(.5):>8.1f}{pct(.95):>8.1f}{pct(.99):>8.1f}   {codes}")
    return {"name": name, "conc": concurrency, "n": n, "err": len(errors), "qps": qps, "p50": pct(.5), "p95": pct(.95), "p99": pct(.99)}

def uploader(payload_obj):
    def fn(conn):
        body, ctype = payload_obj
        return call(conn, "POST", "/api/system/file/upload", body, {**AUTH, "Content-Type": ctype})
    return fn

def getter(path, auth=True):
    def fn(conn):
        headers = AUTH if auth else {}
        return call(conn, "GET", path, headers=headers)
    return fn

# 准备一个大文件（拿它的 url / thumbnail）
body, ctype = multipart({"file": ("load.png", SMALL, "image/png")}, {"fileType": "1"})
c = http.client.HTTPConnection(HOST, PORT, timeout=60)
status, _, data = call(c, "POST", "/api/system/file/upload", body, {**AUTH, "Content-Type": ctype})
d = json.loads(data)["data"]
PREVIEW = d["url"].replace("http://127.0.0.1:8899", "")
THUMB = d["thumbnail"].replace("http://127.0.0.1:8899", "")
DL = d["downloadUrl"].replace("http://127.0.0.1:8899", "")
c.close()

print(f"\n样本：小图 {len(SMALL)}B，中图 {len(MID)}B\n")
print(f"{'场景':<22}{'并发':>5}{'请求':>7}{'失败':>7}{'QPS':>9}{'P50':>8}{'P95':>8}{'P99':>8}   状态码")

res = []
res.append(run_scenario("小图上传(1x1 PNG)", 30, 300, uploader(multipart({"file": ("s.png", SMALL, "image/png")}, {"fileType": "1"}))))
res.append(run_scenario("中图上传(1200x900)", 8, 32, uploader(multipart({"file": ("m.png", MID, "image/png")}, {"fileType": "1"}))))
res.append(run_scenario("预览原图", 50, 500, getter(PREVIEW, auth=False)))
res.append(run_scenario("缩略图(width=200)", 50, 500, getter(THUMB + "?width=200", auth=False)))
res.append(run_scenario("按ID下载", 20, 200, getter(DL, auth=True)))
res.append(run_scenario("分页查询", 50, 500, getter("/api/system/file/page?pageNo=1&pageSize=20", auth=True)))

print("\n==== 汇总 ====")
print(json.dumps(res, ensure_ascii=False, indent=1))
