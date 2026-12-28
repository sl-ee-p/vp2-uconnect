import sys
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as C
def cu(b,i):
    c=b[i]
    if c&0x80==0: return c,i+1
    if c&0xC0==0x80: return ((c&0x3f)<<8)|b[i+1],i+2
    return ((c&0x1f)<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3],i+4
def blob(m,idx):
    o=m.blob[0]+idx; ln,o=cu(m.d,o); return m.d[o:o+ln]
def methods_with_params(path,typename,names):
    m,_=C.info(path); nt=m.rows[2]; out=[]
    for i in range(nt):
        r=m.row(2,i+1)
        if (m.S(r[2])+'.'+m.S(r[1])).lstrip('.')!=typename: continue
        nxt=m.row(2,i+2)[5] if i+1<nt else m.rows[6]+1
        for k in range(r[5],nxt):
            mr=m.row(6,k); n=m.S(mr[3])
            if n in names:
                sg=blob(m,mr[4]); cc=sg[0]; j=1
                if cc&0x10: _,j=cu(sg,j)
                pc,j=cu(sg,j)
                out.append((n,pc,'static' if mr[2]&0x10 else 'inst'))
    return out
if __name__=='__main__':
    path,tn=sys.argv[1],sys.argv[2]
    for n,pc,st in methods_with_params(path,tn,set(sys.argv[3:])): print(f'  {tn}::{n}  params={pc} {st}')
