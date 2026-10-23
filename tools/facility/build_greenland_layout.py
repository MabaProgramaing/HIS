"""Build the Greenland hospital layout dataset from the architect's Archicad PDF (MOH-P01-24).

    python -I tools/facility/build_greenland_layout.py <plans.pdf>

Requires PyMuPDF and Pillow. Writes:
  backend/src/Infrastructure/GreenLand.Persistence/Datasets/greenland-hospital-layout.json.gz
      floors (with extruded-wall segments) and every labelled space, read by FacilityLayoutSeeder;
  backend/src/Presentation/GreenLand.API/FacilityPlans/GLH/<floor>.webp
      each floor's drawing, served to signed-in users only (a hospital's plans are not public).

Coordinates are metres on the 1:100 sheets, origin at ORIGIN_PT, x to the east and y to the south
as drawn. Room labels (Archicad zone stamps) are number / name / "A: n m2"; walls are the 1.42 pt
black cut lines. Anything the drawing does not state is listed in INFERRED and flagged in the output.
"""
import gzip, json, os, re, sys
import pymupdf
from PIL import Image

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
M_PER_PT = 0.0254 / 72 * 100            # 1:100
ORIGIN_PT = (240.0, 95.0)               # common corner of every floor sheet
CROP_PT = (240.0, 95.0, 1100.0, 760.0)  # building extent on every sheet (title block excluded)
TEXTURE_WIDTH = 2048
FLOOR_HEIGHT_M = 3.6                    # not on the plans (no sections supplied): assumed

FLOORS = [  # page index, code, level, English, Arabic
    (1, 'B3', -3, 'Basement Three', 'الطابق السفلي الثالث'),
    (2, 'B2', -2, 'Basement Two', 'الطابق السفلي الثاني'),
    (3, 'B1', -1, 'Basement One', 'الطابق السفلي الأول'),
    (4, 'GF', 0, 'Ground Floor', 'الطابق الأرضي'),
    (5, 'F1', 1, 'First Floor', 'الطابق الأول'),
    (6, 'F2', 2, 'Second Floor', 'الطابق الثاني'),
    (7, 'F3', 3, 'Third Floor', 'الطابق الثالث'),
]

# Drawing name -> (clean English name, Arabic name, space type)
NAMES = {
    'Adult Entertainment': ('Adult Recreation', 'ترفيه البالغين', 'Recreation'),
    'Artificial limbs Workshop': ('Artificial Limbs Workshop', 'ورشة الأطراف الصناعية', 'Workshop'),
    'Auditory Therapy': ('Auditory Therapy', 'العلاج السمعي', 'Therapy'),
    'Basin': ('Basin', 'مغسلة', 'Toilet'),
    'Bulk Storage': ('Bulk Storage', 'المخزن الرئيسي', 'Storage'),
    'C.U.': ('Clean Utility', 'الغرفة النظيفة', 'Utility'),
    'Cafeteria': ('Cafeteria', 'الكافتيريا', 'FoodService'),
    'Centeral Kitchen': ('Central Kitchen', 'المطبخ المركزي', 'FoodService'),
    'Change': ('Changing Room', 'غرفة تبديل الملابس', 'StaffArea'),
    'Changing': ('Changing Room', 'غرفة تبديل الملابس', 'StaffArea'),
    'Clean Linen': ('Clean Linen', 'البياضات النظيفة', 'Storage'),
    'Control': ('X-Ray Control', 'غرفة تحكم الأشعة', 'Diagnostic'),
    'Corridors': ('Corridors', 'الممرات', 'Circulation'),
    'D.U.': ('Dirty Utility', 'الغرفة المتسخة', 'Utility'),
    'Dirty Linen': ('Dirty Linen', 'البياضات المتسخة', 'Utility'),
    'Doctors': ('Doctors Room', 'غرفة الأطباء', 'StaffArea'),
    'Elec.': ('Electrical', 'غرفة الكهرباء', 'Utility'),
    'Electrical Room': ('Electrical Room', 'غرفة الكهرباء', 'Utility'),
    'Elevator': ('Elevator', 'مصعد', 'VerticalCirculation'),
    'Elevator Lobby': ('Elevator Lobby', 'ردهة المصاعد', 'Circulation'),
    'Engineering': ('Engineering', 'الهندسة والصيانة', 'Utility'),
    'Entrance Lobby': ('Entrance Lobby', 'ردهة المدخل', 'Circulation'),
    'Equipment Store': ('Equipment Store', 'مخزن المعدات', 'Storage'),
    'Files & Records': ('Files & Records', 'الملفات والسجلات', 'Office'),
    'Food Stacking': ('Food Stacking', 'تجهيز الطعام', 'FoodService'),
    'Gym & Exercise': ('Gym & Exercise', 'صالة التمارين', 'Therapy'),
    'Head Office': ('Head Office', 'مكتب المدير', 'Office'),
    'Hydrotherapy': ('Hydrotherapy', 'العلاج المائي', 'Therapy'),
    'Isolation': ('Isolation Room', 'غرفة العزل', 'Isolation'),
    'Kids Entertainment': ('Kids Recreation', 'ترفيه الأطفال', 'Recreation'),
    'Kitchinate': ('Kitchenette', 'مطبخ صغير', 'FoodService'),
    'Laboratory': ('Laboratory', 'المختبر', 'Diagnostic'),
    'Laundry': ('Laundry', 'المغسلة', 'Utility'),
    'Linen': ('Linen', 'البياضات', 'Storage'),
    'Lobby': ('Lobby', 'ردهة', 'Circulation'),
    'Lockers': ('Lockers', 'الخزائن', 'StaffArea'),
    'Medical Gases': ('Medical Gases', 'الغازات الطبية', 'Utility'),
    'Medication': ('Medication Room', 'غرفة الأدوية', 'Pharmacy'),
    'Meeting Room': ('Meeting Room', 'قاعة الاجتماعات', 'Office'),
    'Men Praying Area': ('Men Prayer Area', 'مصلى الرجال', 'Prayer'),
    'Nurse Station': ('Nurse Station', 'محطة التمريض', 'NurseStation'),
    'Nurses': ('Nurses Room', 'غرفة الممرضين', 'StaffArea'),
    'OT Room': ('Occupational Therapy', 'العلاج الوظيفي', 'Therapy'),
    'Office': ('Office', 'مكتب', 'Office'),
    'Outpatient / Clinic': ('Outpatient Clinic', 'العيادة الخارجية', 'Clinic'),
    'Outpatient Physical Therapy': ('Outpatient Physical Therapy', 'العلاج الطبيعي الخارجي', 'Therapy'),
    'Pantry': ('Pantry', 'غرفة التحضير', 'FoodService'),
    'Patient Room': ('Patient Room', 'غرفة مرضى', 'PatientRoom'),
    'Ped. Staff': ('Pediatric Staff', 'طاقم الأطفال', 'StaffArea'),
    'Pediatric Therapy': ('Pediatric Therapy', 'علاج الأطفال', 'Therapy'),
    'Pharmacy': ('Pharmacy', 'الصيدلية', 'Pharmacy'),
    'Plaster': ('Plaster Room', 'غرفة الجبس', 'Clinic'),
    'Psychologist': ('Psychologist', 'الأخصائي النفسي', 'Clinic'),
    'Receptionist': ('Reception Desk', 'مكتب الاستقبال', 'Office'),
    'Reciption Lobby & Corridors': ('Reception Lobby & Corridors', 'ردهة الاستقبال والممرات', 'Waiting'),
    'Reciption Lobby & Waiting': ('Reception Lobby & Waiting', 'ردهة الاستقبال والانتظار', 'Waiting'),
    'Rehabilitation': ('Rehabilitation', 'التأهيل', 'Therapy'),
    'Samples': ('Sample Collection', 'سحب العينات', 'Diagnostic'),
    'Secretary': ('Secretary', 'السكرتارية', 'Office'),
    'Sensory Room': ('Sensory Room', 'الغرفة الحسية', 'Therapy'),
    'Shaft': ('Shaft', 'منور خدمات', 'VerticalCirculation'),
    'Speech Therapy': ('Speech Therapy', 'علاج النطق', 'Therapy'),
    'Staff Dining / Lounge Hall': ('Staff Dining & Lounge', 'قاعة طعام واستراحة الموظفين', 'StaffArea'),
    'Staff Only Elevator': ('Staff Elevator', 'مصعد الموظفين', 'VerticalCirculation'),
    'Staff Room': ('Staff Room', 'غرفة الموظفين', 'StaffArea'),
    'Staircas [A]': ('Staircase A', 'الدرج أ', 'VerticalCirculation'),
    'Staircas [B]': ('Staircase B', 'الدرج ب', 'VerticalCirculation'),
    'Steam': ('Steam Room', 'غرفة البخار', 'Therapy'),
    'Steam Gen.': ('Steam Generator', 'مولد البخار', 'Utility'),
    'Store': ('Store', 'مخزن', 'Storage'),
    'Terrace (Open Roof)': ('Terrace (Open Roof)', 'التراس (سطح مكشوف)', 'Outdoor'),
    'W.C.': ('W.C.', 'دورة مياه', 'Toilet'),
    'Washing': ('Washing', 'الغسيل', 'Utility'),
    'Women Praying Area': ('Women Prayer Area', 'مصلى النساء', 'Prayer'),
    'X-Ray Radiography': ('X-Ray Radiography', 'التصوير الشعاعي', 'Diagnostic'),
}

# Beds as drawn (bed symbols counted per room). The sheets print "20 Beds" per ward floor; the
# drawn beds are 17 on F1 and 15 on F2, where the bottom-left bay is Adult Recreation instead.
BEDS = {('F1', '642'): 2, ('F1', '640'): 2, ('F1', '638'): 3, ('F1', '636'): 2, ('F1', '634'): 1,
        ('F1', '632'): 3, ('F1', '630'): 2, ('F1', '628'): 2,
        ('F2', '642'): 2, ('F2', '640'): 2, ('F2', '638'): 3, ('F2', '636'): 2, ('F2', '634'): 1,
        ('F2', '632'): 3, ('F2', '628'): 2}

# What the drawing does not state, and what was assumed instead.
INFERRED = {
    ('F1', '610'): 'Nurse station stamp has no number; 610 is written beside it on the sheet.',
    ('F2', '610'): 'Nurse station stamp has no number; 610 is written beside it on the sheet.',
    ('F1', '630'): 'Two-bed bay with no room stamp; numbered 630 (the gap in the sequence).',
    ('F1', '636'): 'Two-bed bay with no room stamp; numbered 636 (the gap in the sequence).',
    ('F2', '636'): 'Two-bed bay with no room stamp; numbered 636 (the gap in the sequence).',
    ('B1', '304'): 'Staircase B stamp repeats 301; numbered 304 (the gap in the sequence).',
    ('GF', '630'): 'Stamp reads 630 on the ground floor (sequence is 4xx); kept as drawn.',
    ('F2', '513'): 'Stamp reads 513 on the second floor (sequence is 6xx); kept as drawn.',
}
EXTRA = [  # unlabelled bays: floor, number, drawing name, anchor (pt)
    ('F1', '630', 'Patient Room', 0.0, (650.0, 650.0)),
    ('F1', '636', 'Patient Room', 0.0, (1000.0, 470.0)),
    ('F2', '636', 'Patient Room', 0.0, (1000.0, 470.0)),
]


def spans_of(page):
    out = []
    for b in page.get_text('dict')['blocks']:
        for l in b.get('lines', []):
            for s in l['spans']:
                t = s['text'].strip()
                if t:
                    x0, y0, x1, y1 = s['bbox']
                    out.append(dict(t=t, x0=x0, y0=y0, x1=x1, y1=y1, sz=s['size']))
    return out


def stamps(page):
    spans = spans_of(page)
    for a in spans:
        if not (a['t'].startswith('A: ') and abs(a['sz'] - 5.7) < 0.3):
            continue
        area = float(re.search(r'[\d.]+', a['t'][3:]).group())
        cx = (a['x0'] + a['x1']) / 2
        names = sorted((s for s in spans if abs(s['sz'] - 7.6) < 0.4 and a['y0'] - 22 < s['y0'] < a['y0']
                        and s['x0'] - 6 < cx < s['x1'] + 6), key=lambda s: s['y0'])
        top = names[0]['y0'] if names else a['y0']
        nums = sorted((s for s in spans if abs(s['sz'] - 5.7) < 0.3 and re.fullmatch(r"\d{3}'?", s['t'])
                       and top - 12 < s['y0'] < top and abs((s['x0'] + s['x1']) / 2 - cx) < 30),
                      key=lambda s: abs((s['x0'] + s['x1']) / 2 - cx))
        yield (nums[0]['t'] if nums else None), names[0]['t'] if names else None, area, (cx, top)


def walls(page):
    segs = set()
    for p in page.get_drawings():
        if p['type'] != 's' or tuple(round(x, 2) for x in (p.get('color') or ())) != (0, 0, 0) \
                or round(p.get('width') or 0, 2) != 1.42:
            continue
        pts = []
        for it in p['items']:
            if it[0] == 'l':
                pts.append((it[1], it[2]))
            elif it[0] == 're':
                r = it[1]
                c = [pymupdf.Point(r.x0, r.y0), pymupdf.Point(r.x1, r.y0), pymupdf.Point(r.x1, r.y1), pymupdf.Point(r.x0, r.y1)]
                pts += [(c[i], c[(i + 1) % 4]) for i in range(4)]
        for a, b in pts:
            if abs(a.x - b.x) + abs(a.y - b.y) < 0.5:
                continue
            seg = tuple(round(v, 2) for v in ((a.x - ORIGIN_PT[0]) * M_PER_PT, (a.y - ORIGIN_PT[1]) * M_PER_PT,
                                              (b.x - ORIGIN_PT[0]) * M_PER_PT, (b.y - ORIGIN_PT[1]) * M_PER_PT))
            if seg[:2] > seg[2:]:
                seg = seg[2:] + seg[:2]
            segs.add(seg)
    return sorted(segs)


def main(pdf):
    doc = pymupdf.open(pdf)
    plans_dir = os.path.join(REPO, 'backend/src/Presentation/GreenLand.API/FacilityPlans/GLH')
    os.makedirs(plans_dir, exist_ok=True)
    floors, spaces, seen = [], [], set()
    for page_index, code, level, name_en, name_ar in FLOORS:
        page = doc[page_index]
        x0, y0, x1, y1 = CROP_PT
        zoom = TEXTURE_WIDTH / (x1 - x0)
        pix = page.get_pixmap(matrix=pymupdf.Matrix(zoom, zoom), clip=pymupdf.Rect(*CROP_PT), alpha=False)
        img = Image.frombytes('RGB', (pix.width, pix.height), pix.samples)
        img.save(os.path.join(plans_dir, f'{code}.webp'), 'WEBP', quality=80, method=6)
        floors.append(dict(code=code, level=level, nameEn=name_en, nameAr=name_ar,
                           elevationM=round(level * FLOOR_HEIGHT_M, 2), heightM=FLOOR_HEIGHT_M,
                           plan=dict(file=f'{code}.webp', originX=round((x0 - ORIGIN_PT[0]) * M_PER_PT, 3),
                                     originY=round((y0 - ORIGIN_PT[1]) * M_PER_PT, 3),
                                     widthM=round((x1 - x0) * M_PER_PT, 3), heightM=round((y1 - y0) * M_PER_PT, 3)),
                           walls=walls(page)))
        found = list(stamps(page))
        found += [(n, nm, a, pt) for f, n, nm, a, pt in EXTRA if f == code]
        for number, drawn, area, (px, py) in found:
            if drawn is None:
                raise SystemExit(f'{code}: stamp without a name at {px:.0f},{py:.0f}')
            if code == 'B1' and number == '301' and px > 800:   # east stair stamp reads "[A] [B]" / 301
                drawn, number = 'Staircas [B]', '304'
            if drawn == 'Nurse Station' and number is None:
                number = '610'
            if number is None:
                raise SystemExit(f'{code}: "{drawn}" has no number')
            en, ar, kind = NAMES[drawn]
            drawing_number = number
            number = number.replace("'", 'A')
            key = f'{code}-{number}'
            while key in seen:      # the sheets repeat a number for two neighbouring W.C.s
                key += 'B' if not key.endswith('B') else 'B'
            if (round(px), round(py), code) in {(round(s['_px']), round(s['_py']), s['floor']) for s in spaces}:
                continue            # the same stamp extracted twice
            seen.add(key)
            spaces.append(dict(floor=code, code=key, drawingNumber=drawing_number, nameEn=en, nameAr=ar, type=kind,
                               areaM2=area or None, anchorX=round((px - ORIGIN_PT[0]) * M_PER_PT, 2),
                               anchorY=round((py + 6 - ORIGIN_PT[1]) * M_PER_PT, 2),
                               beds=BEDS.get((code, number), 0),
                               note=INFERRED.get((code, number)), _px=px, _py=py))
    for s in spaces:
        s.pop('_px'); s.pop('_py')
        if s['type'] == 'PatientRoom' and not s['beds']:
            raise SystemExit(f"{s['code']}: patient room without a bed count")
    data = dict(
        source='MOH-P01-24 Greenland Hospital, Archicad sheets A.02-A.08 (1:100), 2025-05-31',
        building=dict(code='GLH', nameEn='Green Land Society for Health Development Hospital',
                      nameAr='مستشفى جمعية الأرض الخضراء للتنمية الصحية'),
        wards=[dict(code='IPD-F1', floor='F1', nameEn='First Floor Inpatient Ward', nameAr='جناح المرضى المقيمين - الطابق الأول'),
               dict(code='IPD-F2', floor='F2', nameEn='Second Floor Inpatient Ward', nameAr='جناح المرضى المقيمين - الطابق الثاني')],
        floors=floors, spaces=spaces)
    out = os.path.join(REPO, 'backend/src/Infrastructure/GreenLand.Persistence/Datasets/greenland-hospital-layout.json.gz')
    with gzip.open(out, 'wt', encoding='utf-8', compresslevel=9) as f:
        json.dump(data, f, ensure_ascii=False, separators=(',', ':'))
    print(f'{len(floors)} floors, {len(spaces)} spaces, {sum(s["beds"] for s in spaces)} beds, '
          f'{sum(len(f["walls"]) for f in floors)} wall segments -> {out}')


if __name__ == '__main__':
    main(sys.argv[1])
