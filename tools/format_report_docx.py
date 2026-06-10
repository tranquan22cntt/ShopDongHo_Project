from docx import Document
from docx.shared import Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.text.paragraph import Paragraph
import re


SRC = r"C:\ShopDongHo_Project\MauBaoCaoTotNghiep.docx"
OUT = r"C:\ShopDongHo_Project\MauBaoCaoTotNghiep_DaDinhDang.docx"


def ensure_run_font(run, size=13, bold=None, italic=None):
    run.font.name = "Times New Roman"
    run.font.size = Pt(size)
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic

    rpr = run._r.get_or_add_rPr()
    rfonts = rpr.rFonts
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.append(rfonts)

    for key in ["ascii", "hAnsi", "eastAsia", "cs"]:
        rfonts.set(qn("w:" + key), "Times New Roman")


def set_style_font(styles, style_name, size=13, bold=False, italic=False):
    style = styles[style_name]
    style.font.name = "Times New Roman"
    style.font.size = Pt(size)
    style.font.bold = bold
    style.font.italic = italic
    style.paragraph_format.line_spacing = 1.3
    style.paragraph_format.space_after = Pt(6)

    rpr = style.element.get_or_add_rPr()
    rfonts = rpr.rFonts
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.append(rfonts)

    for key in ["ascii", "hAnsi", "eastAsia", "cs"]:
        rfonts.set(qn("w:" + key), "Times New Roman")

    ppr = style.element.get_or_add_pPr()
    num_pr = ppr.find(qn("w:numPr"))
    if num_pr is not None:
        ppr.remove(num_pr)

    return style


def clear_para(paragraph):
    for child in list(paragraph._p):
        paragraph._p.remove(child)


def add_text(paragraph, text, bold=False, size=13, italic=False):
    run = paragraph.add_run(text)
    ensure_run_font(run, size=size, bold=bold, italic=italic)
    return run


def insert_paragraph_after(paragraph, text="", style=None):
    new_p = OxmlElement("w:p")
    paragraph._p.addnext(new_p)
    new_para = Paragraph(new_p, paragraph._parent)
    if style:
        new_para.style = style
    if text:
        add_text(new_para, text)
    return new_para


def delete_paragraph(paragraph):
    p = paragraph._element
    p.getparent().remove(p)
    paragraph._p = paragraph._element = None


def add_page_break(paragraph):
    run = paragraph.add_run()
    br = OxmlElement("w:br")
    br.set(qn("w:type"), "page")
    run._r.append(br)


def add_simple_field(paragraph, instr):
    run = paragraph.add_run()
    fld = OxmlElement("w:fldSimple")
    fld.set(qn("w:instr"), instr)
    r = OxmlElement("w:r")
    t = OxmlElement("w:t")
    t.text = "Bấm Ctrl+A rồi F9 để cập nhật mục này nếu Word chưa tự cập nhật."
    r.append(t)
    fld.append(r)
    run._r.append(fld)


def add_tc_field(paragraph, entry, table_id):
    run = paragraph.add_run()
    run.font.hidden = True

    fld_begin = OxmlElement("w:fldChar")
    fld_begin.set(qn("w:fldCharType"), "begin")

    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    safe = entry.replace('"', "'")
    instr.text = f' TC "{safe}" \\f {table_id} '

    fld_end = OxmlElement("w:fldChar")
    fld_end.set(qn("w:fldCharType"), "end")

    run._r.append(fld_begin)
    run._r.append(instr)
    run._r.append(fld_end)


def has_tc_field(paragraph):
    return " TC " in paragraph._p.xml


def set_outline_level(paragraph, level=9):
    ppr = paragraph._p.get_or_add_pPr()
    outline = ppr.find(qn("w:outlineLvl"))
    if outline is None:
        outline = OxmlElement("w:outlineLvl")
        ppr.append(outline)
    outline.set(qn("w:val"), str(level))


def main():
    doc = Document(SRC)
    styles = doc.styles

    for section in doc.sections:
        section.page_width = Cm(21)
        section.page_height = Cm(29.7)
        section.top_margin = Cm(2)
        section.bottom_margin = Cm(2)
        section.left_margin = Cm(3)
        section.right_margin = Cm(2)

    set_style_font(styles, "Normal", 13)
    set_style_font(styles, "Heading 1", 15, True)
    set_style_font(styles, "Heading 2", 14, True)
    set_style_font(styles, "Heading 3", 13, True)
    set_style_font(styles, "Caption", 13, False, True)

    for para in doc.paragraphs:
        if para.style.name not in ["Heading 1", "Heading 2", "Heading 3", "Caption"]:
            para.style = styles["Normal"]
        para.paragraph_format.line_spacing = 1.3
        para.paragraph_format.space_after = Pt(6)
        for run in para.runs:
            ensure_run_font(run, 13)

    for para in doc.paragraphs:
        text = para.text.strip()
        replacements = {
            "Hình ảnh 2.14: Sơ đồ Sequence xem thống kê doanh thu của Admin": "Hình 2.14: Sơ đồ Sequence xem thống kê doanh thu của Admin",
            "Hình 4.12: Trang quản AI phân tích kinh doanh": "Hình 4.13: Trang AI phân tích kinh doanh",
            "Hình 4.11: Trang quản mã giảm giá": "Hình 4.11: Trang quản lý mã giảm giá",
        }
        if text in replacements:
            clear_para(para)
            add_text(para, replacements[text])
        elif re.match(r"^Hình\s+\d+(\.\d+)*\s*:", text) or re.match(r"^Bảng\s+\d+(\.\d+)*\s*:", text):
            clear_para(para)
            add_text(para, text)

    paras = doc.paragraphs
    start_ml = next((i for i, p in enumerate(paras) if p.text.strip() == "MỤC LỤC"), None)
    start_intro = next((i for i, p in enumerate(paras) if p.text.strip() == "LỜI MỞ ĐẦU"), None)

    if start_ml is not None and start_intro is not None and start_intro > start_ml:
        for p in list(doc.paragraphs[start_ml + 1:start_intro]):
            delete_paragraph(p)
        toc_anchor = doc.paragraphs[start_ml]
    else:
        toc_anchor = doc.paragraphs[0]

    clear_para(toc_anchor)
    toc_anchor.alignment = WD_ALIGN_PARAGRAPH.CENTER
    toc_anchor.style = styles["Normal"]
    set_outline_level(toc_anchor, 9)
    add_text(toc_anchor, "MỤC LỤC", True, 15)

    field_para = insert_paragraph_after(toc_anchor)
    add_simple_field(field_para, r'TOC \o "1-3" \z')

    break_para = insert_paragraph_after(field_para)
    add_page_break(break_para)

    fig_title = insert_paragraph_after(break_para, style="Normal")
    fig_title.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_outline_level(fig_title, 9)
    add_text(fig_title, "DANH MỤC HÌNH", True, 15)
    fig_field = insert_paragraph_after(fig_title)
    add_text(fig_field, "__DANH_MUC_HINH__")

    break_para = insert_paragraph_after(fig_field)
    add_page_break(break_para)

    tbl_title = insert_paragraph_after(break_para, style="Normal")
    tbl_title.alignment = WD_ALIGN_PARAGRAPH.CENTER
    set_outline_level(tbl_title, 9)
    add_text(tbl_title, "DANH MỤC BẢNG", True, 15)
    tbl_field = insert_paragraph_after(tbl_title)
    add_text(tbl_field, "__DANH_MUC_BANG__")

    break_para = insert_paragraph_after(tbl_field)
    add_page_break(break_para)

    chapter_map = {
        "TỔNG QUAN": "Chương 1. TỔNG QUAN",
        "PHÂN TÍCH HỆ THỐNG": "Chương 2. PHÂN TÍCH HỆ THỐNG",
        "CƠ SỞ DỮ LIỆU": "Chương 3. CƠ SỞ DỮ LIỆU",
        "THIẾT KẾ GIAO DIỆN": "Chương 4. THIẾT KẾ GIAO DIỆN",
        "KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN": "Chương 5. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN",
        "KẾT LUẬN": "Chương 5. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN",
    }
    seen_chapter_values = set()

    intro_seen = False
    for para in doc.paragraphs:
        text = para.text.strip()
        if not text:
            continue

        if text == "LỜI MỞ ĐẦU":
            intro_seen = True
            para.style = styles["Normal"]
            para.alignment = WD_ALIGN_PARAGRAPH.CENTER
            set_outline_level(para, 9)
            continue

        if not intro_seen:
            para.style = styles["Normal"]
            set_outline_level(para, 9)
            continue

        if text in chapter_map and chapter_map[text] not in seen_chapter_values:
            seen_chapter_values.add(chapter_map[text])
            clear_para(para)
            para.style = styles["Heading 1"]
            para.alignment = WD_ALIGN_PARAGRAPH.CENTER
            add_text(para, chapter_map[text], True, 15)
            continue

        if re.match(r"^\d+\.\d+(\.\d+)?\.?\s+", text):
            level = 3 if re.match(r"^\d+\.\d+\.\d+", text) else 2
            para.style = styles[f"Heading {level}"]
            para.alignment = WD_ALIGN_PARAGRAPH.LEFT
        elif re.match(r"^[123]\.\s+", text) and (
            "Kết luận" in text or "Kết quả đạt được" in text or "Hướng phát triển" in text
        ):
            para.style = styles["Heading 2"]

    figure_captions = []
    table_captions = []

    content_started_for_captions = False
    for para in doc.paragraphs:
        text = para.text.strip()
        if text == "LỜI MỞ ĐẦU":
            content_started_for_captions = True

        if re.match(r"^Hình\s+\d+(\.\d+)*\s*:", text):
            para.style = styles["Caption"]
            para.alignment = WD_ALIGN_PARAGRAPH.CENTER
            if content_started_for_captions and text not in figure_captions:
                figure_captions.append(text)
        elif re.match(r"^Bảng\s+\d+(\.\d+)*\s*:", text):
            para.style = styles["Caption"]
            para.alignment = WD_ALIGN_PARAGRAPH.CENTER
            if content_started_for_captions and text not in table_captions:
                table_captions.append(text)

    for para in list(doc.paragraphs):
        text = para.text.strip()
        if text == "__DANH_MUC_HINH__":
            clear_para(para)
            if figure_captions:
                add_text(para, figure_captions[0])
                current = para
                for caption in figure_captions[1:]:
                    current = insert_paragraph_after(current)
                    add_text(current, caption)
            else:
                add_text(para, "Chưa có hình trong báo cáo.")
        elif text == "__DANH_MUC_BANG__":
            clear_para(para)
            if table_captions:
                add_text(para, table_captions[0])
                current = para
                for caption in table_captions[1:]:
                    current = insert_paragraph_after(current)
                    add_text(current, caption)
            else:
                add_text(para, "Chưa có bảng trong báo cáo.")

    for table in doc.tables:
        table.autofit = True
        for row in table.rows:
            for cell in row.cells:
                for para in cell.paragraphs:
                    para.paragraph_format.line_spacing = 1.15
                    para.paragraph_format.space_after = Pt(3)
                    for run in para.runs:
                        ensure_run_font(run, 12)

    settings = doc.settings.element
    update_fields = settings.find(qn("w:updateFields"))
    if update_fields is None:
        update_fields = OxmlElement("w:updateFields")
        settings.append(update_fields)
    update_fields.set(qn("w:val"), "true")

    doc.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
