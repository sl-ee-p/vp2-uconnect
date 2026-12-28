import sys,struct
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as C
from il_strings import method_bodies,us_heap
path=sys.argv[1]; want=set(sys.argv[2:])
m,_=C.info(path); us=us_heap(m)
memref={}
for i in range(m.rows.get(0xA,0)):
    r=m.row(0xA,i+1); t,ix=C.coded(r[0],C.MR); cls=None
    if t==1 and ix: q=m.row(1,ix); cls=m.S(q[1])
    elif t==2 and ix: q=m.row(2,ix); cls=m.S(q[1])
    memref[0x0A000000|(i+1)]=(cls,m.S(r[1]))
md={}
for i in range(m.rows[6]): md[0x06000000|(i+1)]=m.S(m.row(6,i+1)[3])
for tn,mn,code in method_bodies(m):
    if mn in want:
        seq=[]
        for j in range(len(code)-4):
            if code[j]==0x72:
                tok=struct.unpack_from('<I',code,j+1)[0]
                if tok>>24==0x70 and (tok&0xffffff) in us: seq.append((j,'"%s"'%us[tok&0xffffff]))
            if code[j] in (0x28,0x6f):
                tok=struct.unpack_from('<I',code,j+1)[0]
                if tok in memref: seq.append((j,'%s::%s'%memref[tok]))
                elif tok in md: seq.append((j,'this::%s'%md[tok]))
        print('==',tn.split('.')[-1]+'::'+mn,'len',len(code)); print('  '+'\n  '.join('%04x %s'%x for x in seq))
