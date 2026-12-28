"""Read-only method/field signature decoder for ECMA-335 metadata (stdlib only)."""
import sys,struct
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as C
from sig_counts import cu,blob
PRIM={0x01:'void',0x02:'bool',0x03:'char',0x04:'sbyte',0x05:'byte',0x06:'short',0x07:'ushort',0x08:'int',0x09:'uint',0x0a:'long',0x0b:'ulong',0x0c:'float',0x0d:'double',0x0e:'string',0x1c:'object',0x18:'IntPtr',0x19:'UIntPtr',0x16:'TypedReference'}
class Dec:
    def __init__(s,m): s.m=m; s.scopes=set()
    def tname(s,coded):
        t,ix=C.coded(coded,C.TDOR); m=s.m
        if t==2:
            r=m.row(2,ix); return (m.S(r[2])+'.'+m.S(r[1])).lstrip('.')+'{def}'
        if t==1:
            r=m.row(1,ix); n=(m.S(r[2])+'.'+m.S(r[1])).lstrip('.')
            sc,six=C.coded(r[0],C.RS)
            if sc==0x23: a=m.row(0x23,six); s.scopes.add(m.S(a[6])); return n+'['+m.S(a[6])+']'
            if sc==1:    # nested: resolution scope is TypeRef
                q=m.row(1,six); return m.S(q[1])+'/'+m.S(r[1])
            return n
        return 'typespec'
    def ty(s,b,i):
        e=b[i]; i+=1
        if e in PRIM: return PRIM[e],i
        if e in (0x11,0x12):
            c,i=cu(b,i); return s.tname(c),i
        if e==0x1d: x,i=s.ty(b,i); return x+'[]',i
        if e in (0x0f,0x10): x,i=s.ty(b,i); return x+('*' if e==0x0f else '&'),i
        if e==0x1b:
            i+=1; c,i=cu(b,i); n,i=cu(b,i); args=[]
            for _ in range(n): a,i=s.ty(b,i); args.append(a)
            return s.tname(c)+'<'+','.join(args)+'>',i
        if e in (0x13,0x1e): n,i=cu(b,i); return ('!%d'%n),i
        if e in (0x1f,0x20): c,i=cu(b,i); x,i=s.ty(b,i); return x,i   # modreq/opt
        if e==0x14:
            x,i=s.ty(b,i); rank,i=cu(b,i); return x+'[,]',i
        return '?0x%x'%e,i
    def method(s,sig):
        cc=sig[0]; i=1
        if cc&0x10: _,i=cu(sig,i)
        pc,i=cu(sig,i); ret,i=s.ty(sig,i); ps=[]
        for _ in range(pc):
            if sig[i]==0x41: i+=1
            p,i=s.ty(sig,i); ps.append(p)
        return ret,ps
def dump(path,typename,names=None,nonprivate=True):
    m,_=C.info(path); d=Dec(m); nt=m.rows[2]
    for i in range(nt):
        r=m.row(2,i+1)
        if (m.S(r[2])+'.'+m.S(r[1])).lstrip('.')!=typename: continue
        nxt=m.row(2,i+2)[5] if i+1<nt else m.rows[6]+1
        print('TYPE',typename,'extends',(d.tname(r[3]) if r[3] else None))
        for k in range(r[5],nxt):
            mr=m.row(6,k); n=m.S(mr[3])
            if names and n not in names: continue
            if nonprivate and (mr[2]&7) in (0,1): continue
            ret,ps=d.method(blob(m,mr[4]))
            fl=mr[2]
            print('   %s%s%s %s %s(%s)'%('static ' if fl&0x10 else '','abstract ' if fl&0x400 else ('virtual ' if fl&0x40 else ''),['','','fam&asm','asm','protected','protected-internal','public'][fl&7].ljust(0),ret,n,', '.join(ps)))
        return d
if __name__=='__main__':
    path,tn=sys.argv[1],sys.argv[2]; names=set(sys.argv[3:]) or None
    d=dump(path,tn,names)
    if d: print('   scopes:',sorted(d.scopes))
