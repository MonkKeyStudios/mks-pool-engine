"""Plot ball trajectories + table geometry from the CSVs written by `dotnet run --project tests/MksPool.Tests -- plot <dir>`."""
import sys, csv, collections
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Circle
d = sys.argv[1]; out = sys.argv[2] if len(sys.argv) > 2 else d + "/paths.png"
fig, ax = plt.subplots(figsize=(13, 7))
ax.set_facecolor("#1d6b3a")
for r in csv.DictReader(open(d + "/table.csv")):
    ax_, ay, bx, by, rad = (float(r[k]) for k in ("ax", "ay", "bx", "by", "r"))
    if r["kind"] == "rail": ax.plot([ax_, bx], [ay, by], color="#c9a46a", lw=3)
    elif r["kind"] == "jaw": ax.plot([ax_, bx], [ay, by], color="#e8d9b0", lw=2)
    elif r["kind"] == "tip": ax.add_patch(Circle((ax_, ay), rad, color="#ffd27f"))
    elif r["kind"] == "pocket": ax.add_patch(Circle((ax_, ay), rad, fill=False, ec="black", lw=1.5, ls="--"))
paths = collections.defaultdict(list)
for r in csv.DictReader(open(d + "/paths.csv")): paths[int(r["ball"])].append((float(r["x"]), float(r["y"])))
cmap = plt.get_cmap("tab20")
for b, pts in paths.items():
    xs, ys = zip(*pts)
    ax.plot(xs, ys, color="white" if b == 0 else cmap(b % 20), lw=1.6 if b == 0 else 1.1)
    ax.add_patch(Circle(pts[0], 0.028575, color="white" if b == 0 else cmap(b % 20), alpha=0.35))
    ax.add_patch(Circle(pts[-1], 0.028575, color="white" if b == 0 else cmap(b % 20), ec="black"))
ev = list(csv.DictReader(open(d + "/events.csv")))
for e in ev:
    if e["kind"] == "Pocket": ax.plot(float(e["x"]), float(e["y"]), "kx", ms=10)
ax.set_aspect("equal"); ax.set_xlim(-1.45, 1.45); ax.set_ylim(-0.8, 0.8)
ax.set_title(f"Break shot: {len(ev)} events  (hollow = start, solid = rest, dashed = pocket capture zones)")
plt.tight_layout(); plt.savefig(out, dpi=90); print("saved", out)
