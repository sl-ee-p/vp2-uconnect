"""Heuristic: map #US strings to the methods whose IL bodies contain an ldstr of them (read-only)."""
import sys,re,struct
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as C
from sig_counts import cu
def us_heap(m):
    o,sz=m.st['#US']; h=m.d[o:o+sz]; res={}; i=1
    while i<len(h):
        ln,j=cu(h,i)
        if ln==0: i=j; continue
        res[i]=h[j:j+ln-1].decode('utf-16le','replace'); i=j+ln
    return res
def method_bodies(m):
    out=[]
    nt=m.rows[2]
    for i in range(nt):
        r=m.row(2,i+1); tn=(m.S(r[2])+'.'+m.S(r[1])).lstrip('.')
        nxt=m.row(2,i+2)[5] if i+1<nt else m.rows[6]+1
        for k in range(r[5],nxt):
            mr=m.row(6,k); rva=mr[0]
            if not rva: continue
            o=m.r2o(rva); b=m.d[o]
            if b&3==2: size=b>>2; code=o+1
            else:
                hs=(struct.unpack_from('<H',m.d,o)[0]>>12)*4; size=struct.unpack_from('<I',m.d,o+4)[0]; code=o+hs
            out.append((tn,m.S(mr[3]),m.d[code:code+size]))
    return out
def scan(path,patterns):
    m,_=C.info(path); us=us_heap(m); bodies=method_bodies(m)
    memref={}
    for i in range(m.rows.get(0xA,0)):
        r=m.row(0xA,i+1); t,ix=C.coded(r[0],C.MR); cls=None
        if t==1 and ix: q=m.row(1,ix); cls=m.S(q[1])
        elif t==2 and ix: q=m.row(2,ix); cls=m.S(q[1])
        memref[0x0A000000|(i+1)]=(cls,m.S(r[1]))
    idx={k:v for k,v in us.items() if any(re.search(p,v,re.I) for p in patterns)}
    for tn,mn,code in bodies:
        strs=[];calls=[]
        for j in range(len(code)-4):
            if code[j]==0x72:
                tok=struct.unpack_from('<I',code,j+1)[0]
                if tok>>24==0x70 and (tok&0xffffff) in us: strs.append(us[tok&0xffffff])
            if code[j] in (0x28,0x6f):
                tok=struct.unpack_from('<I',code,j+1)[0]
                if tok in memref: calls.append('%s::%s'%memref[tok])
        if any(re.search(p,s,re.I) for s in strs for p in patterns):
            print('METHOD',tn+'::'+mn,'len',len(code)); print('   strings:',strs[:20]); print('   calls:',sorted(set(calls))[:30])
if __name__=='__main__':
    scan(sys.argv[1],sys.argv[2:])
