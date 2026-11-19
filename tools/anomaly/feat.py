# Trích đặc trưng patch (ResNet18 layer2+layer3, ảnh 1024) cho mọi ảnh OK / NG, lưu cache .npy (chỉ đọc ảnh gốc)
import os, sys, time, cv2, numpy as np, torch, torchvision
torch.set_num_threads(2)
R = r"E:\ProjectVision\ImageOR6\训练图片-平面检测上"
OUT = os.path.dirname(os.path.abspath(__file__))
SIZE = int(os.environ.get("SIZE", "1024")); NORM = os.environ.get("NORM", "0") == "1"; TAG = os.environ.get("TAG", "cache")

class Feat(torch.nn.Module):
    """Đầu vào giống app (DnnNode): RGB 0..1, size×size. Chuẩn hóa ImageNet nằm trong mô hình."""
    def __init__(self):
        super().__init__()
        m = torchvision.models.resnet18(weights="IMAGENET1K_V1").eval()
        self.stem = torch.nn.Sequential(m.conv1, m.bn1, m.relu, m.maxpool, m.layer1)
        self.l2, self.l3 = m.layer2, m.layer3
        self.register_buffer("mean", torch.tensor([0.485, 0.456, 0.406]).view(1, 3, 1, 1))
        self.register_buffer("std", torch.tensor([0.229, 0.224, 0.225]).view(1, 3, 1, 1))
        self.pool = torch.nn.AvgPool2d(3, 1, 1)
    def forward(self, x):
        if NORM: x = torch.clamp(x * (0.42 / x.mean(dim=(1, 2, 3), keepdim=True)), 0, 1)   # can bang do sang anh
        x = (x - self.mean) / self.std
        f2 = self.l2(self.stem(x)); f3 = self.l3(f2)
        f3 = torch.nn.functional.interpolate(f3, size=f2.shape[-2:], mode="bilinear", align_corners=False)
        return torch.cat([self.pool(f2), self.pool(f3)], 1)   # [1, 384, S/8, S/8]

def load(p):
    g = cv2.imdecode(np.fromfile(p, dtype=np.uint8), cv2.IMREAD_GRAYSCALE)
    g = cv2.resize(g, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    return torch.from_numpy(np.repeat(g[None, None].astype(np.float32) / 255, 3, 1))

if __name__ == "__main__":
    net = Feat().eval()
    torch.save(net.state_dict(), os.path.join(OUT, "feat.pt"))
    os.makedirs(os.path.join(OUT, TAG), exist_ok=True)
    files = [(d, f) for d in ("OK", "NG") for f in sorted(os.listdir(os.path.join(R, d))) if f.endswith(".bmp")]
    t0 = time.time()
    for i, (d, f) in enumerate(files):
        o = os.path.join(OUT, TAG, f[:-4] + ".npy")
        if os.path.exists(o): continue
        with torch.no_grad(): y = net(load(os.path.join(R, d, f)))[0]
        np.save(o, y.numpy().astype(np.float16))
        print(f"{i+1}/{len(files)} {f} {time.time()-t0:.0f}s", flush=True)
    print("XONG", flush=True)
