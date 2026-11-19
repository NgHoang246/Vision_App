# Danh gia trung thuc: 4 nhom OK; moi anh OK cham bang bo nho dung tu 3 nhom con lai; NG cham bang moi nhom (lay trung binh)
import os, glob, numpy as np, torch, cv2
torch.set_num_threads(2)
D = os.path.dirname(os.path.abspath(__file__)); C = os.path.join(D, os.environ.get("TAG", "cache"))
BANK = int(os.environ.get("BANK", "30000")); PROJ = int(os.environ.get("PROJ", "128")); SEED = 0
rng = np.random.default_rng(SEED)
P = torch.from_numpy((rng.standard_normal((384, PROJ)) / np.sqrt(PROJ)).astype(np.float32))   # chieu ngau nhien 384 -> PROJ

def feats(name):
    f = torch.from_numpy(np.load(os.path.join(C, name + ".npy")).astype(np.float32))      # [384, H, W]
    c, h, w = f.shape
    return (f.reshape(c, -1).T @ P), h, w                                                   # [HW, PROJ]

ok = sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(C, "OK_*.npy")))
ng = sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(C, "NG_*.npy")))
F = {n: feats(n) for n in ok + ng}
folds = [ok[i::4] for i in range(4)]

def bank_of(names):
    X = torch.cat([F[n][0] for n in names])
    idx = torch.from_numpy(rng.choice(len(X), size=min(BANK, len(X)), replace=False))
    return X[idx]

def score(name, B):
    X, h, w = F[name]
    d = torch.cat([torch.cdist(X[i:i + 4096], B).min(1).values for i in range(0, len(X), 4096)])
    m = cv2.GaussianBlur(d.reshape(h, w).numpy(), (0, 0), 1.0)
    return float(m.max()), m

res = {}
for k in range(4):
    B = bank_of([n for j, f in enumerate(folds) if j != k for n in f])
    for n in folds[k]: res[n] = score(n, B)[0]
    for n in ng: res[n + f"#{k}"] = score(n, B)[0]
    print("fold", k, "done", flush=True)
oks = sorted((res[n], n) for n in ok)
ngs = sorted((np.mean([res[n + f'#{k}'] for k in range(4)]), n) for n in ng)
print("OK top:", [(round(s, 2), n) for s, n in oks[-8:]])
print("NG:", [(round(s, 2), n) for s, n in ngs])
hard = [s for s, n in ngs if int(n.split("_")[1]) >= 15]
print("separable?", min(hard) > oks[-1][0], "| NG15-20 min", round(min(hard), 2), "| OK max", round(oks[-1][0], 2))
