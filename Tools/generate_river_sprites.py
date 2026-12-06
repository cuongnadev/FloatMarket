import math
import os
from PIL import Image, ImageDraw

BOARD_DIR = os.path.join("Assets", "_Game", "Resources", "Sprites", "Board")
UI_SLICED_DIR = os.path.join("Assets", "_Game", "Art", "Sprites", "UI", "Sliced")

S = 1024        # Vẽ độ phân giải 4x để khử răng cưa cực mịn
OUT_SIZE = 256  # Xuất 256x256 (trong Unity đặt Pixels Per Unit = 256 => đúng 1.0 unit/ô)

# Bảng màu chuẩn của Float Market
INK = (45, 33, 24, 255)          # #2D2118 Viền mực nâu đậm
FOAM = (242, 252, 251, 255)      # #F2FCFB Bọt sóng trắng kem
PLAYER_CORE = (99, 220, 224, 255)# #63DCE0 Dòng chảy ngọc sáng (người chơi vẽ)
FIXED_CORE = (70, 176, 184, 255) # #46B0B8 Dòng lạch cố định (sẫm hơn chút để phân biệt)
BAMBOO = (223, 193, 131, 255)    # #DFC183 Cọc tre gỗ
BAMBOO_HI = (248, 232, 192, 255) # Điểm sáng trên đầu cọc tre
BUOY_RED = (217, 56, 41, 255)    # #D93829 Phao nổi nhỏ trên luồng người vẽ
BUOY_HI = (255, 148, 128, 255)
GREEN = (39, 174, 96, 255)       # #27AE60 Xanh lá nút Đặt / Chạy
GREEN_DARK = (27, 130, 70, 255)
RED = (217, 56, 41, 255)         # #D93829 Đỏ nút Xóa / Dừng
RED_DARK = (165, 36, 26, 255)
CREAM = (253, 248, 238, 255)     # #FDF8EE Kem sáng

# Độ rộng nửa luồng (tính theo S = 1024) — dùng chung cho Straight, Curve, Merge để khớp 100%
HW_INK = 216
HW_FOAM = 194
HW_CORE = 160


def save_downsampled(img: Image.Image, path: str, size: int = OUT_SIZE):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    out = img.resize((size, size), Image.Resampling.LANCZOS)
    out.save(path, "PNG")
    print(f"[OK] {path} ({size}x{size})")


def draw_piling(draw: ImageDraw.ImageDraw, cx: float, cy: float, r: int = 38):
    """Vẽ 1 đầu cọc tre tròn nhìn từ trên xuống (dùng cho lạch cố định)."""
    draw.ellipse([cx - r - 12, cy - r - 12, cx + r + 12, cy + r + 12], fill=INK)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=BAMBOO)
    draw.ellipse([cx - r * 0.55, cy - r * 0.55, cx + r * 0.25, cy + r * 0.25], fill=BAMBOO_HI)


def draw_buoy(draw: ImageDraw.ImageDraw, cx: float, cy: float, r: int = 28):
    """Vẽ 1 phao tiêu nổi nhỏ màu đỏ cam (dùng cho luồng người chơi vẽ)."""
    draw.ellipse([cx - r - 10, cy - r - 10, cx + r + 10, cy + r + 10], fill=INK)
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=BUOY_RED)
    draw.ellipse([cx - r * 0.5, cy - r * 0.5, cx + r * 0.15, cy + r * 0.15], fill=BUOY_HI)


# ============================================================
# 1. Ô LƯỚI NƯỚC TRỐNG (tile_water_grid.png)
# ============================================================
def make_water_grid():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img, "RGBA")

    # Viền ô vuông siêu mảnh mờ + 4 dấu gạch góc kiểu Railbound
    line_col = (130, 215, 222, 70)
    corner_col = (175, 238, 242, 130)
    d.rectangle([4, 4, S - 5, S - 5], outline=line_col, width=8)

    tick = 95
    w = 14
    # 4 góc chữ L mảnh
    for (x0, y0, dx, dy) in [(8, 8, 1, 1), (S - 9, 8, -1, 1), (8, S - 9, 1, -1), (S - 9, S - 9, -1, -1)]:
        d.line([(x0, y0), (x0 + dx * tick, y0)], fill=corner_col, width=w)
        d.line([(x0, y0), (x0, y0 + dy * tick)], fill=corner_col, width=w)

    # 2 nét gợn sóng lăn tăn nhẹ giữa mặt nước
    ripple = (170, 235, 240, 85)
    d.arc([230, 310, 520, 410], start=200, end=340, fill=ripple, width=14)
    d.arc([490, 620, 790, 720], start=200, end=340, fill=ripple, width=14)

    save_downsampled(img, os.path.join(BOARD_DIR, "tile_water_grid.png"))

# ============================================================
# 1b. HAI SPRITE RIÊNG CHO THỦY TRIỀU: NƯỚC LỚN & NƯỚC RÒNG
# ============================================================
def make_water_tide_sprites():
    # --- A. NƯỚC LỚN (tile_water_high.png): xanh đậm sâu, nhiều gợn sóng mạnh ---
    img_hi = Image.new("RGBA", (S, S), (18, 76, 88, 145))
    d = ImageDraw.Draw(img_hi, "RGBA")

    # Viền ô + 4 góc chữ L màu xanh ngọc tươi
    d.rectangle([4, 4, S - 5, S - 5], outline=(145, 228, 236, 95), width=8)
    tick, w = 95, 14
    for (x0, y0, dx, dy) in [(8, 8, 1, 1), (S - 9, 8, -1, 1), (8, S - 9, 1, -1), (S - 9, S - 9, -1, -1)]:
        d.line([(x0, y0), (x0 + dx * tick, y0)], fill=(190, 245, 250, 165), width=w)
        d.line([(x0, y0), (x0, y0 + dy * tick)], fill=(190, 245, 250, 165), width=w)

    # 3 làn sóng nước lớn cong nổi rõ + điểm bọt sáng
    wave_col = (210, 250, 252, 145)
    d.arc([160, 200, 500, 320], start=195, end=345, fill=wave_col, width=20)
    d.arc([470, 440, 840, 570], start=195, end=345, fill=wave_col, width=22)
    d.arc([200, 690, 560, 820], start=195, end=345, fill=wave_col, width=20)
    d.ellipse([540, 260, 576, 296], fill=(235, 253, 255, 130))
    d.ellipse([360, 540, 392, 572], fill=(235, 253, 255, 120))

    save_downsampled(img_hi, os.path.join(BOARD_DIR, "tile_water_high.png"))

    # --- B. NƯỚC RÒNG (tile_water_low.png): xanh cạn ngả vàng, lộ mảng cát phù sa đáy sông ---
    img_lo = Image.new("RGBA", (S, S), (118, 192, 172, 140))
    d = ImageDraw.Draw(img_lo, "RGBA")

    # Các dải cát phù sa mềm lấp ló dưới làn nước cạn
    sand_patch = (228, 200, 144, 115)
    d.ellipse([130, 180, 470, 390], fill=sand_patch)
    d.ellipse([510, 560, 890, 830], fill=sand_patch)
    d.ellipse([580, 190, 810, 340], fill=(235, 210, 158, 90))

    # Viền ô + 4 góc chữ L màu vàng kem ấm
    d.rectangle([4, 4, S - 5, S - 5], outline=(245, 232, 192, 105), width=8)
    for (x0, y0, dx, dy) in [(8, 8, 1, 1), (S - 9, 8, -1, 1), (8, S - 9, 1, -1), (S - 9, S - 9, -1, -1)]:
        d.line([(x0, y0), (x0 + dx * tick, y0)], fill=(252, 240, 202, 175), width=w)
        d.line([(x0, y0), (x0, y0 + dy * tick)], fill=(252, 240, 202, 175), width=w)

    # 1 nét gợn nước tĩnh mảnh (mặt sông cạn êm)
    d.arc([310, 460, 690, 550], start=205, end=335, fill=(248, 244, 224, 115), width=14)

    save_downsampled(img_lo, os.path.join(BOARD_DIR, "tile_water_low.png"))


# ============================================================
# 2. LUỒNG THẲNG (W <-> E) — dùng cho cả Player và Fixed
# ============================================================
def make_track_straight(filename: str, is_fixed: bool):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cy = S // 2
    core = FIXED_CORE if is_fixed else PLAYER_CORE

    # 3 lớp đồng tâm nối sát từ cạnh trái x=0 đến cạnh phải x=S
    d.rectangle([0, cy - HW_INK, S, cy + HW_INK], fill=INK)
    d.rectangle([0, cy - HW_FOAM, S, cy + HW_FOAM], fill=FOAM)
    d.rectangle([0, cy - HW_CORE, S, cy + HW_CORE], fill=core)

    # Các vệt dòng chảy bọt trắng mảnh dọc giữa luồng
    for x0 in (120, 440, 760):
        d.rounded_rectangle([x0, cy - 16, x0 + 160, cy + 16], radius=16, fill=FOAM)

    # Cọc tre (luồng cố định) hoặc Phao đỏ (luồng người vẽ) dọc 2 bên mép
    if is_fixed:
        for cx in (190, 512, 834):
            draw_piling(d, cx, cy - HW_INK - 14, r=36)
            draw_piling(d, cx, cy + HW_INK + 14, r=36)
    else:
        for cx in (280, 744):
            draw_buoy(d, cx, cy - HW_INK - 10, r=26)
            draw_buoy(d, cx, cy + HW_INK + 10, r=26)

    save_downsampled(img, os.path.join(BOARD_DIR, filename))


# ============================================================
# 3. LUỒNG CONG 90° (E <-> S, tâm góc dưới-phải S,S)
# ============================================================
def make_track_curve(filename: str, is_fixed: bool):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)  # Draw chuẩn trên RGBA sẽ ghi đè alpha=0 khi khoét lỗ!
    R = S // 2
    core = FIXED_CORE if is_fixed else PLAYER_CORE

    def ring(radius: int, color):
        d.ellipse([S - radius, S - radius, S + radius, S + radius], fill=color)

    # Vẽ các vòng tròn đồng tâm từ ngoài vào trong, sau cùng khoét lỗ trong suốt
    ring(R + HW_INK, INK)
    ring(R + HW_FOAM, FOAM)
    ring(R + HW_CORE, core)
    ring(R - HW_CORE, FOAM)
    ring(R - HW_FOAM, INK)
    ring(R - HW_INK, (0, 0, 0, 0))

    # Vệt sóng trắng uốn theo đường cong tâm R
    for deg in (202, 225, 248):
        a1 = math.radians(deg - 6)
        a2 = math.radians(deg + 6)
        pts = []
        for k in range(7):
            ang = a1 + (a2 - a1) * (k / 6.0)
            pts.append((S + R * math.cos(ang), S + R * math.sin(ang)))
        d.line(pts, fill=FOAM, width=30, joint="curve")

    # Đặt cọc tre / phao tiêu theo góc cung tròn (tránh sát biên 180° và 270°)
    if is_fixed:
        for deg in (200, 225, 250):
            rad = math.radians(deg)
            draw_piling(d, S + (R + HW_INK + 14) * math.cos(rad), S + (R + HW_INK + 14) * math.sin(rad), r=36)
        rad_in = math.radians(225)
        draw_piling(d, S + (R - HW_INK - 14) * math.cos(rad_in), S + (R - HW_INK - 14) * math.sin(rad_in), r=34)
    else:
        for deg in (208, 242):
            rad = math.radians(deg)
            draw_buoy(d, S + (R + HW_INK + 10) * math.cos(rad), S + (R + HW_INK + 10) * math.sin(rad), r=26)
        rad_in = math.radians(225)
        draw_buoy(d, S + (R - HW_INK - 10) * math.cos(rad_in), S + (R - HW_INK - 10) * math.sin(rad_in), r=26)

    save_downsampled(img, os.path.join(BOARD_DIR, filename))


# ============================================================
# 4. NGÃ BA HỢP LƯU CHỮ T (W, E, S)
# ============================================================
def make_track_merge_t():
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = S // 2

    # Vẽ lần lượt lớp Mực -> Bọt trắng -> Lõi nước cho cả 2 nhánh để giao điểm nối mượt
    for hw, col in [(HW_INK, INK), (HW_FOAM, FOAM), (HW_CORE, FIXED_CORE)]:
        d.rectangle([0, c - hw, S, c + hw], fill=col)
        d.rectangle([c - hw, c, c + hw, S], fill=col)

    # Sóng trắng 3 hướng
    d.rounded_rectangle([120, c - 16, 300, c + 16], radius=16, fill=FOAM)
    d.rounded_rectangle([724, c - 16, 904, c + 16], radius=16, fill=FOAM)
    d.rounded_rectangle([c - 16, 720, c + 16, 900], radius=16, fill=FOAM)

    # Cọc tre ở 2 vai trên và 2 góc trong phía dưới
    draw_piling(d, 220, c - HW_INK - 14, r=36)
    draw_piling(d, 804, c - HW_INK - 14, r=36)
    draw_piling(d, c - HW_INK - 22, c + HW_INK + 22, r=36)
    draw_piling(d, c + HW_INK + 22, c + HW_INK + 22, r=36)

    save_downsampled(img, os.path.join(BOARD_DIR, "track_merge_t.png"))

# ============================================================
# 4b. NGÃ 3 UỐN CONG KIỂU RAILBOUND (Đầu chung E, nhánh thẳng W, nhánh cong S)
# ============================================================
def make_track_switch(filename: str, is_fixed: bool):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = S // 2
    R = S // 2
    core = FIXED_CORE if is_fixed else PLAYER_CORE

    def draw_curve_ring(radius: int, color):
        d.ellipse([S - radius, S - radius, S + radius, S + radius], fill=color)

    # 1) Vẽ lớp Mực -> Bọt trắng -> Lõi nước cho cả Nhánh cong (E-S) lẫn Đường thẳng (W-E)
    #    Vẽ lớp ngoài trước, lớp trong sau để chỗ nhập luồng liền mạch không bị đường mực cắt ngang!
    for hw, col in [(HW_INK, INK), (HW_FOAM, FOAM), (HW_CORE, core)]:
        # Nhánh cong E-S (tạo mask tạm bằng 2 vòng tròn để không đè lên góc trên-trái)
        curve_layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        cd = ImageDraw.Draw(curve_layer)
        cd.ellipse([S - (R + hw), S - (R + hw), S + (R + hw), S + (R + hw)], fill=col)
        cd.ellipse([S - (R - hw), S - (R - hw), S + (R - hw), S + (R - hw)], fill=(0, 0, 0, 0))
        img.alpha_composite(curve_layer)
        d = ImageDraw.Draw(img)
        # Đường thẳng ngang W-E
        d.rectangle([0, c - hw, S, c + hw], fill=col)

    # 2) Vệt sóng trắng trên đường thẳng và đường cong
    d.rounded_rectangle([110, c - 14, 290, c + 14], radius=14, fill=FOAM)
    d.rounded_rectangle([720, c - 14, 900, c + 14], radius=14, fill=FOAM)
    pts = []
    for k in range(7):
        ang = math.radians(205 + 35 * (k / 6.0))
        pts.append((S + R * math.cos(ang), S + R * math.sin(ang)))
    d.line(pts, fill=FOAM, width=28, joint="curve")

    # 3) Mũi tên trắng mảnh ở gần đầu chung (E) để người chơi thấy rõ hướng hợp lưu
    arrow = [(620, c - 64), (725, c), (620, c + 64)]
    d.polygon(arrow, fill=FOAM)
    d.line(arrow + [arrow[0]], fill=INK, width=18, joint="curve")

    # 4) Cọc tre (cố định) hoặc Phao đỏ (người vẽ) ở các mép ngoài không vướng luồng
    marker = draw_piling if is_fixed else draw_buoy
    marker(d, 260, c - HW_INK - 14, r=32 if is_fixed else 24)
    marker(d, 764, c - HW_INK - 14, r=32 if is_fixed else 24)
    marker(d, 220, c + HW_INK + 14, r=32 if is_fixed else 24)

    save_downsampled(img, os.path.join(BOARD_DIR, filename))


# ============================================================
# 5. BỘ 5 ICON HUD CÒN THIẾU THEO BỐ CỤC RAILBOUND
# ============================================================
def make_hud_icons():
    # 5a. icon_home.png (Ngôi nhà góc trên-trái)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Thân nhà
    d.rounded_rectangle([240, 470, 784, 870], radius=45, fill=CREAM, outline=INK, width=42)
    # Cửa gỗ
    d.rounded_rectangle([435, 610, 589, 860], radius=28, fill=BAMBOO, outline=INK, width=32)
    # Mái nhà đỏ son
    roof = [(512, 160), (880, 500), (144, 500)]
    d.polygon(roof, fill=RED, outline=INK)
    d.line([roof[0], roof[1], roof[2], roof[0]], fill=INK, width=42, joint="curve")
    save_downsampled(img, os.path.join(UI_SLICED_DIR, "icon_home.png"))

    # 5b. icon_mode_place.png (Mũi tên xuống xanh lá = Đặt luồng)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([180, 770, 844, 860], radius=36, fill=BAMBOO, outline=INK, width=34)
    arrow_down = [(420, 170), (604, 170), (604, 470), (745, 470), (512, 720), (279, 470), (420, 470)]
    d.polygon(arrow_down, fill=GREEN)
    d.line(arrow_down + [arrow_down[0]], fill=INK, width=38, joint="curve")
    save_downsampled(img, os.path.join(UI_SLICED_DIR, "icon_mode_place.png"))

    # 5c. icon_mode_erase.png (Mũi tên lên đỏ = Xóa/Nhấc luồng)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([180, 770, 844, 860], radius=36, fill=BAMBOO, outline=INK, width=34)
    arrow_up = [(512, 160), (745, 410), (604, 410), (604, 710), (420, 710), (420, 410), (279, 410)]
    d.polygon(arrow_up, fill=RED)
    d.line(arrow_up + [arrow_up[0]], fill=INK, width=38, joint="curve")
    save_downsampled(img, os.path.join(UI_SLICED_DIR, "icon_mode_erase.png"))

    # 5d & 5e. Nút Chạy / Dừng góc dưới-phải (hình thoi kiểu biển báo Railbound)
    for fname, main_col, dark_col, is_stop in [
        ("btn_go_compass.png", GREEN, GREEN_DARK, False),
        ("btn_stop_compass.png", RED, RED_DARK, True),
    ]:
        img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        diamond = [(512, 80), (944, 512), (512, 944), (80, 512)]
        inner = [(512, 160), (864, 512), (512, 864), (160, 512)]
        d.polygon(diamond, fill=BAMBOO)
        d.line(diamond + [diamond[0]], fill=INK, width=44, joint="curve")
        d.polygon(inner, fill=main_col)
        d.line(inner + [inner[0]], fill=INK, width=32, joint="curve")
        if is_stop:
            # Hình vuông Dừng màu kem ở giữa
            d.rounded_rectangle([372, 372, 652, 652], radius=38, fill=CREAM, outline=INK, width=34)
        else:
            # Mũi tên Play hướng phải màu kem ở giữa
            tri = [(410, 320), (710, 512), (410, 704)]
            d.polygon(tri, fill=CREAM)
            d.line(tri + [tri[0]], fill=INK, width=34, joint="curve")
        save_downsampled(img, os.path.join(UI_SLICED_DIR, fname))


def main():
    make_water_grid()
    make_water_tide_sprites()
    make_track_straight("track_player_straight.png", is_fixed=False)
    make_track_curve("track_player_curve.png", is_fixed=False)
    make_track_straight("track_fixed_straight.png", is_fixed=True)
    make_track_curve("track_fixed_curve.png", is_fixed=True)
    make_track_switch("track_player_switch.png", is_fixed=False)
    make_track_switch("track_merge_t.png", is_fixed=True)
    make_hud_icons()
    print("\nHoan tat tao toan bo Sprite Mat song & HUD bo sung!")


if __name__ == "__main__":
    main()