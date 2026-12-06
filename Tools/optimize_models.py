import os
import tempfile
from PIL import Image
import trimesh
import pymeshlab

RAW_DIR = os.path.join("RawModels_GLB")
OUT_BASE_DIR = os.path.join("Assets", "_Game", "Art", "Models")

# Mức tam giác cân bằng giữa độ mượt y như GLB gốc và hiệu năng mobile (~40x nhẹ hơn gốc)
TARGET_FACES = {
    "Boat_Small": 10000,
    "Mother_Boat": 10000,
    "Bank_Palm": 10000,
    "Bridge": 6000,
    "Anchor": 6000,
    "Pole_Watermelon": 5000,
    "Pole_Pineapple": 5000,
}

MAX_TEX_SIZE = 1024


def fix_mtl_brightness(mtl_path: str):
    """Sua lai thong so vat lieu mac dinh cua MeshLab (Kd 0.4 -> 1.0, tat bong nhua Ks)."""
    if not os.path.isfile(mtl_path):
        return
    with open(mtl_path, "r", encoding="utf-8", errors="ignore") as f:
        text = f.read()
    text = text.replace("Kd 0.400000 0.400000 0.400000", "Kd 1.000000 1.000000 1.000000")
    text = text.replace("Ks 1.000000 1.000000 1.000000", "Ks 0.000000 0.000000 0.000000")
    with open(mtl_path, "w", encoding="utf-8") as f:
        f.write(text)


def optimize_one_glb(glb_path: str, name: str, target_faces: int):
    out_dir = os.path.join(OUT_BASE_DIR, name)
    os.makedirs(out_dir, exist_ok=True)
    out_obj = os.path.join(out_dir, f"{name}.obj")

    with tempfile.TemporaryDirectory() as tmp_dir:
        tmp_obj = os.path.join(tmp_dir, f"{name}.obj")

        # 1) Doc GLB qua trimesh va xuat OBJ trung gian
        scene = trimesh.load(glb_path)
        mesh = scene.to_geometry() if isinstance(scene, trimesh.Scene) else scene
        mesh.export(tmp_obj)

        # 2) Nap vao PyMeshLab, HAN KIN dinh trung o duong cat UV truoc khi giam mat
        ms = pymeshlab.MeshSet()
        ms.load_new_mesh(tmp_obj)
        ms.meshing_remove_duplicate_vertices()
        orig_faces = ms.current_mesh().face_number()

        # 3) Giam mat giu UV tren khoi kin (preserveboundary=False de khong bi nhan vo)
        ms.meshing_decimation_quadric_edge_collapse_with_texture(
            targetfacenum=target_faces,
            targetperc=0,
            qualitythr=0.3,
            preserveboundary=False,
            planarquadric=True,
        )

        # 4) Tinh lai vector phap tuyen muot cho toan bo be mat
        ms.compute_normal_per_vertex()

        new_faces = ms.current_mesh().face_number()
        ms.save_current_mesh(out_obj)

    # 5) Sua file .mtl cho sang dung mau goc & thu nho anh texture neu > 1024px
    fix_mtl_brightness(out_obj + ".mtl")
    for fname in os.listdir(out_dir):
        if fname.lower().endswith((".png", ".jpg", ".jpeg")):
            tex_path = os.path.join(out_dir, fname)
            with Image.open(tex_path) as img:
                if max(img.size) > MAX_TEX_SIZE:
                    img.thumbnail((MAX_TEX_SIZE, MAX_TEX_SIZE), Image.Resampling.LANCZOS)
                    img.save(tex_path, quality=92)

    size_kb = os.path.getsize(out_obj) / 1024
    print(f"[OK] {name}: {orig_faces} -> {new_faces} tris | OBJ = {size_kb:.0f} KB")


def main():
    if not os.path.isdir(RAW_DIR):
        print(f"Không thấy thư mục {RAW_DIR}!")
        return

    for fname in sorted(os.listdir(RAW_DIR)):
        if not fname.lower().endswith(".glb"):
            continue
        name = os.path.splitext(fname)[0]
        target = TARGET_FACES.get(name, 6000)
        optimize_one_glb(os.path.join(RAW_DIR, fname), name, target)


if __name__ == "__main__":
    main()