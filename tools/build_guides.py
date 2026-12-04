"""Rebuild v2.1 guides from reviewed source narratives; Python 3.13 + python-docx.

TOCs are native, updateable fields. --pages supplies their cached page results
from a LibreOffice PDF render; this makes the saved DOCX and PDF agree before
the next interactive field update. No Word automation is used.
"""
from pathlib import Path
import argparse,json,re
from docx import Document
from docx.shared import Inches,Pt,RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.enum.text import WD_ALIGN_PARAGRAPH,WD_TAB_ALIGNMENT,WD_TAB_LEADER
from docx.enum.style import WD_STYLE_TYPE

ROOT=Path(__file__).resolve().parent.parent
DATE='December 3, 2026'
KINDS=['User Guide','Engineering Guide','Quick Start Guide']

def field(paragraph,kind,value=None):
 run=paragraph.add_run()
 node=OxmlElement('w:instrText' if kind=='instruction' else 'w:fldChar')
 if kind=='instruction':node.text=value;node.set(qn('xml:space'),'preserve')
 else:node.set(qn('w:fldCharType'),kind)
 run._r.append(node)

def setup(kind,headings,pages):
 doc=Document();s=doc.sections[0];s.page_width=Inches(8.5);s.page_height=Inches(11)
 s.top_margin=s.bottom_margin=s.left_margin=s.right_margin=Inches(1)
 for name in ['TOC 1','TOC 2']:
  if name not in doc.styles:doc.styles.add_style(name,WD_STYLE_TYPE.PARAGRAPH)
 for style in doc.styles:
  if style.type!=WD_STYLE_TYPE.PARAGRAPH:continue
  style.font.name='Times New Roman';style.font.color.rgb=RGBColor(0,0,0)
  fonts=style.element.get_or_add_rPr().get_or_add_rFonts()
  for attribute in list(fonts.attrib):
   if attribute.endswith('Theme'):del fonts.attrib[attribute]
  for script in ['ascii','hAnsi','eastAsia','cs']:fonts.set(qn('w:'+script),'Times New Roman')
 normal=doc.styles['Normal'];normal.font.size=Pt(12);normal.paragraph_format.line_spacing=1.1;normal.paragraph_format.space_after=Pt(6)
 for name,size in [('Title',19),('Heading 1',15),('Heading 2',13),('TOC Heading',15)]:
  st=doc.styles[name];st.font.size=Pt(size);st.font.bold=True;st.paragraph_format.keep_with_next=True;st.paragraph_format.space_before=Pt(12);st.paragraph_format.space_after=Pt(6)
 for node in doc.styles['Title'].element.xpath('./w:pPr/w:pBdr/w:bottom'):node.set(qn('w:val'),'nil')
 for name in ['TOC 1','TOC 2']:
  st=doc.styles[name];st.font.size=Pt(11);st.paragraph_format.space_before=Pt(0);st.paragraph_format.space_after=Pt(3);st.paragraph_format.keep_with_next=False
  st.paragraph_format.tab_stops.add_tab_stop(Inches(6.5),WD_TAB_ALIGNMENT.RIGHT,WD_TAB_LEADER.DOTS)
 doc.styles['TOC 2'].paragraph_format.left_indent=Inches(.2)
 header=s.header.paragraphs[0];header.text='Website Analytics 2.1';header.style='Header';header.runs[0].font.size=Pt(10)
 footer=s.footer.paragraphs[0];footer.alignment=WD_ALIGN_PARAGRAPH.CENTER;footer.add_run('Page ').font.size=Pt(10)
 field(footer,'begin');field(footer,'instruction',' PAGE ');field(footer,'end')
 s.different_first_page_header_footer=True
 p=doc.add_paragraph('Website Analytics','Title');p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.paragraph_format.space_before=Pt(115);p.paragraph_format.space_after=Pt(8)
 for run in p.runs:run.font.size=Pt(32);run.font.color.rgb=RGBColor.from_string('123353')
 p=doc.add_paragraph('2.1');p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.paragraph_format.space_after=Pt(34)
 p.runs[0].font.size=Pt(18);p.runs[0].font.color.rgb=RGBColor.from_string('63768D')
 p=doc.add_paragraph(kind,'Subtitle');p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.paragraph_format.space_after=Pt(18)
 p.runs[0].font.size=Pt(24);p.runs[0].italic=False;p.runs[0].font.color.rgb=RGBColor(0,0,0)
 purposes={'User Guide':'Set up your websites, explore reports and customize your workspace.','Engineering Guide':'Architecture, source structure and application maintenance.','Quick Start Guide':'Connect Google, add a website and open your first report.'}
 p=doc.add_paragraph(purposes[kind]);p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.paragraph_format.left_indent=Inches(.55);p.paragraph_format.right_indent=Inches(.55)
 p=doc.add_paragraph('Last updated '+DATE);p.alignment=WD_ALIGN_PARAGRAPH.CENTER;p.paragraph_format.space_before=Pt(100)
 p.runs[0].font.size=Pt(11);p.runs[0].font.color.rgb=RGBColor.from_string('63768D')
 doc.add_page_break();doc.add_paragraph('Contents','TOC Heading')
 field(doc.add_paragraph(),'begin');p=doc.paragraphs[-1];field(p,'instruction',' TOC \\o "1-2" \\h \\z \\u ');field(p,'separate')
 for index,(level,title) in enumerate(headings,1):
  p=doc.add_paragraph(style='TOC '+str(level));link=OxmlElement('w:hyperlink');link.set(qn('w:anchor'),'guide_heading_'+str(index))
  r=OxmlElement('w:r');t=OxmlElement('w:t');t.text=title;r.append(t);link.append(r);p._p.append(link)
  p.add_run('\t'+str(pages.get(title,1)))
 field(doc.add_paragraph(),'end');doc.add_page_break()
 doc.core_properties.title='Website Analytics 2.1 '+kind;doc.core_properties.author='';doc.core_properties.last_modified_by='';doc.core_properties.comments='';doc.core_properties.subject=kind+' for Website Analytics 2.1';doc.core_properties.keywords='Website Analytics 2.1; Build 6; MIT'
 return doc

def table(doc,block):
 rows=[line.split('~') for line in block.splitlines() if line and not line.startswith('!')]
 widths=[3.25,3.25] if rows[0][0]=='Supported languages' else [1.75,4.75]
 t=doc.add_table(rows=0,cols=2);t.autofit=False
 for column,width in zip(t.columns,widths):column.width=Inches(width)
 for i,values in enumerate(rows):
  cells=t.add_row().cells
  for cell,value,width in zip(cells,values,widths):
   cell.width=Inches(width);cell.text=value
   for p in cell.paragraphs:
    p.paragraph_format.space_after=Pt(4);p.paragraph_format.line_spacing=1.05;p.paragraph_format.keep_with_next=(i==0)
    for r in p.runs:r.font.size=Pt(11);r.bold=(i==0)
   props=cell._tc.get_or_add_tcPr();borders=OxmlElement('w:tcBorders')
   for edge in ['top','bottom','left','right']:
    node=OxmlElement('w:'+edge);node.set(qn('w:val'),'single');node.set(qn('w:sz'),'4');node.set(qn('w:color'),'D9D9D9');borders.append(node)
   props.append(borders)
   if i==0:
    shade=OxmlElement('w:shd');shade.set(qn('w:fill'),'E8EDF2');props.append(shade)
  if i==0:
   node=OxmlElement('w:tblHeader');t.rows[-1]._tr.get_or_add_trPr().append(node)
  node=OxmlElement('w:cantSplit');t.rows[-1]._tr.get_or_add_trPr().append(node)
 doc.add_paragraph().paragraph_format.space_after=Pt(0)

def build(kind,pages):
 source=(ROOT/'tools/guide-content'/f'{kind.replace(" ","_")}.txt').read_text(encoding='utf-8-sig')
 headings=[(len(m[1]),m[2]) for m in re.finditer(r'(?m)^(#{1,2}) (.+)$',source)]
 doc=setup(kind,headings,pages);heading_index=0;step_numbering=None
 source=re.sub(r'(?m)^(#{1,2} .+)$',r'\n\n\1\n\n',source)
 for block in re.split(r'\n\s*\n',source.strip()):
  if block.startswith('#'):
   step_numbering=None;marks,title=block.split(' ',1);p=doc.add_paragraph(title,'Heading '+str(len(marks)));heading_index+=1
   start=OxmlElement('w:bookmarkStart');start.set(qn('w:id'),str(heading_index));start.set(qn('w:name'),'guide_heading_'+str(heading_index))
   end=OxmlElement('w:bookmarkEnd');end.set(qn('w:id'),str(heading_index));p._p.insert(0,start);p._p.append(end)
  elif block.startswith('!table '):table(doc,block[7:])
  elif block.startswith('!step '):
   if step_numbering is None:
    numbering=doc.part.numbering_part.element;abstract_id=max(int(n.get(qn('w:abstractNumId'))) for n in numbering.findall(qn('w:abstractNum')))+1
    abstract=OxmlElement('w:abstractNum');abstract.set(qn('w:abstractNumId'),str(abstract_id));level=OxmlElement('w:lvl');level.set(qn('w:ilvl'),'0')
    for name,value in [('start','1'),('numFmt','decimal'),('lvlText','%1.'),('lvlJc','left')]:
     node=OxmlElement('w:'+name);node.set(qn('w:val'),value);level.append(node)
    abstract.append(level);numbering.append(abstract);step_numbering=numbering.add_num(abstract_id).numId
   p=doc.add_paragraph(block[6:],'List Number');num=p._p.get_or_add_pPr().get_or_add_numPr();num.get_or_add_ilvl().val=0;num.get_or_add_numId().val=step_numbering;p.paragraph_format.left_indent=Inches(.25);p.paragraph_format.first_line_indent=Inches(-.25);p.paragraph_format.tab_stops.add_tab_stop(Inches(.25))
  else:doc.add_paragraph(' '.join(block.splitlines()))
 name='Website_Analytics_2_1_'+kind.replace(' ','_')+'.docx';target=ROOT/'docs/guides'/name;doc.save(target)
 print(json.dumps({'file':name,'words':len(source.split()),'headings':len(headings)}))

if __name__=='__main__':
 parser=argparse.ArgumentParser();parser.add_argument('--pages',type=Path);args=parser.parse_args()
 pages=json.loads(args.pages.read_text(encoding='utf-8')) if args.pages else {}
 for kind in KINDS:build(kind,pages.get(kind,{}))
