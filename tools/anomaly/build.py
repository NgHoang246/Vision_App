# Build PatchCore-lite ONNX for the app's "dlanom" module (OpenCV DNN), with honest 4-fold threshold
import os, sys, glob, time, numpy as np, torch, cv2
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from feat import Feat, load, R
torch.set_num_threads(2)
D = os.path.dirname(os.path.abspath(__file__)); C = os.path.join(D, os.environ.get("TAG", "cache_n")); SIZE = int(os.environ.get("SIZE", "1024")); NAME = os.environ.get("NAME", "or6_anomaly")
CORE = int(os.environ.get("CORE", "8000")); PROJ = int(os.environ.get("PROJ", "128"))
rng = np.random.default_rng(0)
P = torch.from_numpy((rng.standard_normal((384, PROJ)) / np.sqrt(PROJ)).astype(np.float32))

def feats(n):
    f = torch.from_numpy(np.load(os.path.join(C, n + ".npy")).astype(np.float32)); c, h, w = f.shape
    return f.reshape(c, -1).T @ P, h, w

def coreset(X, k, pool=60000):
    X = X[torch.from_numpy(rng.choice(len(X), size=min(pool, len(X)), replace=False))]
    sel = [int(rng.integers(len(X)))]; d = torch.cdist(X, X[sel]).squeeze(1)
    for _ in range(k - 1):
        i = int(d.argmax()); sel.append(i); d = torch.minimum(d, torch.cdist(X, X[i:i + 1]).squeeze(1))
    return X[sel]

G = torch.tensor(cv2.getGaussianKernel(5, 1.0) @ cv2.getGaussianKernel(5, 1.0).T, dtype=torch.float32)[None, None]
def amap(X, h, w, B):
    d = torch.cat([torch.cdist(X[i:i + 4096], B).min(1).values for i in range(0, len(X), 4096)]).reshape(1, 1, h, w)
    return torch.nn.functional.conv2d(d, G, padding=2)[0, 0]

ok = sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(C, "OK_*.npy")))
ng = sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(C, "NG_*.npy")))
F = {n: feats(n) for n in ok + ng}
folds = [ok[i::4] for i in range(4)]
cv = {}
t = time.time()
for k in range(4):
    B = coreset(torch.cat([F[n][0] for j, f in enumerate(folds) if j != k for n in f]), CORE)
    for n in folds[k]: cv[n] = float(amap(*F[n], B).max())
    for n in ng: cv.setdefault(n, []).append(float(amap(*F[n], B).max()))
    print("fold", k, f"{time.time()-t:.0f}s", flush=True)
okmax = max(cv[n] for n in ok); ngs = {n: float(np.mean(cv[n])) for n in ng}
print("CV OK top:", sorted(round(cv[n], 2) for n in ok)[-5:])
print("CV NG:", sorted((round(v, 2), n) for n, v in ngs.items()))
thr = round(okmax + 0.5 * (min([v for v in ngs.values() if v > okmax] or [okmax + 0.2]) - okmax), 2)
print("threshold", thr, "| OK max", round(okmax, 2))

# Final model: bank from all OK
B = coreset(torch.cat([F[n][0] for n in ok]), CORE)

class Model(torch.nn.Module):
    def __init__(self):
        super().__init__()
        self.f = Feat(); self.f.load_state_dict(torch.load(os.path.join(D, "feat.pt")))
        self.proj = torch.nn.Conv2d(384, PROJ, 1, bias=False); self.proj.weight.data = P.T.reshape(PROJ, 384, 1, 1).clone()
        self.mem = torch.nn.Conv2d(PROJ, CORE, 1, bias=False); self.mem.weight.data = B.reshape(CORE, PROJ, 1, 1).clone()
        self.register_buffer("m2", (B * B).sum(1).reshape(1, CORE, 1, 1))
        self.blur = torch.nn.Conv2d(1, 1, 5, padding=2, bias=False); self.blur.weight.data = G.clone()
    def forward(self, x):
        z = self.proj(self.f(x))
        d2 = (z * z).sum(1, keepdim=True) - 2 * self.mem(z) + self.m2
        d = torch.sqrt(torch.clamp(-torch.nn.functional.max_pool3d(-d2.unsqueeze(1), (CORE, 1, 1)).squeeze(1), min=1e-6))
        return self.blur(d)                                    # [1,1,H/8,W/8] anomaly map; score = max

m = Model().eval()
import feat as _f; _f.NORM = True
onnx = os.path.join(D, NAME + ".onnx")
torch.onnx.export(m, torch.zeros(1, 3, SIZE, SIZE), onnx, opset_version=13, input_names=["input"], output_names=["map"], dynamo=False)
print("exported", os.path.getsize(onnx) // 1024, "KB")

# Verify with OpenCV DNN exactly like the app (BlobFromImage 1/255, swapRB, 1024)
net = cv2.dnn.readNetFromONNX(onnx)
rows = []
for d, lab in (("OK", "OK"), ("NG", "NG")):
    for f in sorted(os.listdir(os.path.join(R, d))):
        if not f.endswith(".bmp"): continue
        g = cv2.imdecode(np.fromfile(os.path.join(R, d, f), dtype=np.uint8), cv2.IMREAD_GRAYSCALE)
        g = cv2.resize(g, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
        blob = cv2.dnn.blobFromImage(cv2.cvtColor(g, cv2.COLOR_GRAY2BGR), 1 / 255, (SIZE, SIZE), (0, 0, 0), swapRB=True, crop=False)
        net.setInput(blob); t0 = time.time(); o = net.forward(); ms = (time.time() - t0) * 1000
        ref = float(o.max())
        rows.append((lab, f, float(o.max()), ref, ms))
diff = max(abs(r[2] - r[3]) for r in rows)
print("opencv vs torch max diff", round(diff, 4), "| ms/img", round(np.mean([r[4] for r in rows])))
with open(os.path.join(D, NAME + "_scores.csv"), "w") as fh:
    fh.write("label,file,cv_score_fold,score_full_bank\n")
    for lab, f, s, _, _ in rows:
        n = f[:-4]; c = cv[n] if lab == "OK" else ngs[n]
        fh.write(f"{lab},{f},{c:.3f},{s:.3f}\n")
with open(os.path.join(D, NAME + "_threshold.txt"), "w") as fh: fh.write(str(thr))
ok_full = max(r[2] for r in rows if r[0] == "OK"); ng_hard = sorted((round(r[2], 2), r[1]) for r in rows if r[0] == "NG")
print("FULL OK max", round(ok_full, 2), "| NG", ng_hard[:6])
