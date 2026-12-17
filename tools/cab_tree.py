import sys,re,os,shutil,xml.etree.ElementTree as ET
src,dst=sys.argv[1],sys.argv[2]
root=ET.parse(os.path.join(src,'_setup.xml')).getroot()
dst=os.path.abspath(dst)
n=0
def walk(el,cur):
    global n
    for ch in el.findall('characteristic'):
        t=ch.get('type')
        if t=='FileOperation': walk(ch,cur); continue
        ex=ch.find("characteristic[@type='Extract']")
        mk=ch.find("characteristic[@type='MakeDir']")
        if ex is not None:
            s=[p.get('value') for p in ex.findall('parm') if p.get('name')=='Source'][0]
            p=os.path.abspath(os.path.join(dst,cur.lstrip('\\').replace('\\',os.sep),t))
            assert p.startswith(dst+os.sep),p
            os.makedirs(os.path.dirname(p),exist_ok=True); shutil.copyfile(os.path.join(src,s),p); n+=1
        else:
            d=t.replace('%InstallDir%','\\Applications\\UConnectApp\\PROG')
            walk(ch,d)
walk(root.find("characteristic[@type='FileOperation']"),'')
print('files placed:',n)
