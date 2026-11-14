"""PLC giả Modbus TCP (slave) để thử Vision App khi chưa có PLC thật.

Modbus Poll và Vision App đều là master, nên cần một slave ở giữa đóng vai PLC:

    python tools/plc_sim.py              # nghe 0.0.0.0:502
    python tools/plc_sim.py --port 1502  # cổng khác (nếu 502 đang bận)

- Vision App: Giao tiếp › PLC: IP 127.0.0.1, cổng như trên, bật "Dùng PLC", Lưu; rồi bấm AUTO.
- Modbus Poll: Connection › Modbus TCP/IP, 127.0.0.1, cùng cổng. Đọc / ghi Holding Register (FC03 / FC06 / FC16),
  địa chỉ đếm từ 0 (Modbus Poll: Setup › Read/Write Definition, Address = 100 là D100; tắt "PLC Addresses (Base 1)").
  Ghi D100 = 3 để trigger CAM3 (99 = mọi camera); xem D101 (1 bận / 2 xong / 3 lỗi), D110, D112, D114, D116
  (kết quả CAM1..4: 1 OK / 2 NG / 3 lỗi).

Chỉ dùng thư viện chuẩn. Mọi lệnh ghi được in ra màn hình kèm địa chỉ client.
"""
import argparse
import socket
import struct
import threading
import time

regs = {}
lock = threading.Lock()


def log(msg):
    print(time.strftime("%H:%M:%S"), msg, flush=True)


def handle(conn, addr):
    who = f"{addr[0]}:{addr[1]}"
    log(f"+ kết nối {who}")
    buf = b""
    try:
        while True:
            d = conn.recv(4096)
            if not d:
                break
            buf += d
            while len(buf) >= 7:
                tid, pid, ln, uid = struct.unpack(">HHHB", buf[:7])
                if len(buf) < 6 + ln:
                    break
                pdu = buf[7:6 + ln]
                buf = buf[6 + ln:]
                fc = pdu[0]
                with lock:
                    if fc in (3, 4):  # đọc holding / input register (dùng chung một bảng)
                        start, cnt = struct.unpack(">HH", pdu[1:5])
                        if not 1 <= cnt <= 125:
                            resp = bytes([fc | 0x80, 3])
                        else:
                            vals = [regs.get(start + i, 0) for i in range(cnt)]
                            resp = bytes([fc, cnt * 2]) + b"".join(struct.pack(">H", v) for v in vals)
                    elif fc == 6:
                        a, v = struct.unpack(">HH", pdu[1:5])
                        if regs.get(a) != v:
                            log(f"  {who} ghi D{a} = {v}")
                        regs[a] = v
                        resp = pdu[:5]
                    elif fc == 16:
                        a, cnt, _bc = struct.unpack(">HHB", pdu[1:6])
                        vals = [struct.unpack(">H", pdu[6 + 2 * i:8 + 2 * i])[0] for i in range(cnt)]
                        for i, v in enumerate(vals):
                            regs[a + i] = v
                        log(f"  {who} ghi D{a}..D{a + cnt - 1} = {vals}")
                        resp = pdu[:5]
                    else:
                        resp = bytes([fc | 0x80, 1])  # mã hàm không hỗ trợ
                conn.sendall(struct.pack(">HHHB", tid, 0, len(resp) + 1, uid) + resp)
    except OSError:
        pass
    finally:
        conn.close()
        log(f"- ngắt {who}")


def main():
    ap = argparse.ArgumentParser(description="PLC giả Modbus TCP cho Vision App")
    ap.add_argument("--host", default="0.0.0.0")
    ap.add_argument("--port", type=int, default=502)
    args = ap.parse_args()
    s = socket.socket()
    s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    s.bind((args.host, args.port))
    s.listen(8)
    log(f"PLC giả nghe {args.host}:{args.port} (Ctrl+C để dừng)")
    try:
        while True:
            c, a = s.accept()
            threading.Thread(target=handle, args=(c, a), daemon=True).start()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
