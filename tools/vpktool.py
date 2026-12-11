"""Minimal VPK v2 (Source 2) reader: list and extract."""
import struct, sys, os, fnmatch

def read_cstr(f):
    b = bytearray()
    while True:
        c = f.read(1)
        if c == b"\0" or not c:
            return b.decode("utf-8", "replace")
        b += c

class Vpk:
    def __init__(self, path):
        self.path = path
        self.entries = {}
        with open(path, "rb") as f:
            sig, ver, tree = struct.unpack("<III", f.read(12))
            assert sig == 0x55AA1234, hex(sig)
            if ver == 2:
                f.read(16)
                hdr = 28
            else:
                hdr = 12
            self.data_off = hdr + tree
            while True:
                ext = read_cstr(f)
                if not ext:
                    break
                while True:
                    d = read_cstr(f)
                    if not d:
                        break
                    while True:
                        n = read_cstr(f)
                        if not n:
                            break
                        crc, pre, arc, off, ln, term = struct.unpack("<IHHIIH", f.read(18))
                        preload = f.read(pre)
                        full = (d.strip() + "/" if d.strip() else "") + n + "." + ext
                        self.entries[full] = (crc, preload, arc, off, ln)

    def read(self, name):
        crc, preload, arc, off, ln = self.entries[name]
        if ln == 0:
            return preload
        if arc == 0x7FFF:
            p, o = self.path, self.data_off + off
        else:
            p = self.path.replace("_dir.vpk", "_%03d.vpk" % arc)
            o = off
        with open(p, "rb") as f:
            f.seek(o)
            return preload + f.read(ln)

if __name__ == "__main__":
    cmd, path = sys.argv[1], sys.argv[2]
    v = Vpk(path)
    if cmd == "ls":
        pat = sys.argv[3] if len(sys.argv) > 3 else "*"
        for k, e in sorted(v.entries.items()):
            if fnmatch.fnmatch(k, pat):
                print(k, len(e[1]) + e[4])
    elif cmd == "x":
        pat, out = sys.argv[3], sys.argv[4]
        for k in v.entries:
            if fnmatch.fnmatch(k, pat):
                dst = os.path.join(out, k)
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                with open(dst, "wb") as g:
                    g.write(v.read(k))
                print("extracted", k)
