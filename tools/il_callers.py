import sys,struct,glob
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as C
from il_strings import method_bodies,us_heap
target=sys.argv[1]
for path in sys.argv[2:]:
    m,_=C.info(path); us=us_heap(m)
    ids={}
    for i in range(m.rows.get(0xA,0)):
        r=m.row(0xA,i+1)
        if m.S(r[1])==target: ids[0x0A000000|(i+1)]=1
    # MethodDef token for target when defined in same assembly
    md={}
    for i in range(m.rows[6]):
        if m.S(m.row(6,i+1)[3])==target: md[0x06000000|(i+1)]=1
    for tn,mn,code in method_bodies(m):
        hits=[]
        for j in range(len(code)-4):
            if code[j] in (0x28,0x6f):
                tok=struct.unpack_from('<I',code,j+1)[0]
                if tok in ids or tok in md: hits.append(j)
        if hits:
            strs=[us[struct.unpack_from('<I',code,j+1)[0]&0xffffff] for j in range(len(code)-4) if code[j]==0x72 and struct.unpack_from('<I',code,j+1)[0]>>24==0x70 and (struct.unpack_from('<I',code,j+1)[0]&0xffffff) in us]
            print(path.split('/')[-1],tn+'::'+mn,'x%d'%len(hits),'| strings:',strs[:8])
