"""Minimal read-only ECMA-335 metadata reader (no execution). Python 3, stdlib only."""
import struct,sys
class Meta:
    def __init__(s,path):
        d=s.d=open(path,'rb').read()
        e=struct.unpack_from('<I',d,0x3c)[0]
        nsec=struct.unpack_from('<H',d,e+6)[0]; osz=struct.unpack_from('<H',d,e+20)[0]
        opt=e+24; magic=struct.unpack_from('<H',d,opt)[0]
        dd=opt+(96 if magic==0x10b else 112)
        s.secs=[struct.unpack_from('<8sIIII',d,opt+osz+40*i) for i in range(nsec)]
        clr_rva=struct.unpack_from('<I',d,dd+14*8)[0]
        co=s.r2o(clr_rva)
        s.cor_flags=struct.unpack_from('<I',d,co+16)[0]
        mr=struct.unpack_from('<I',d,co+8)[0]; mo=s.r2o(mr)
        assert d[mo:mo+4]==b'BSJB'
        vl=struct.unpack_from('<I',d,mo+12)[0]
        s.runtime=d[mo+16:mo+16+vl].split(b'\0')[0].decode()
        p=mo+16+vl+2; ns=struct.unpack_from('<H',d,p)[0]; p+=2
        st={}
        for _ in range(ns):
            off,sz=struct.unpack_from('<II',d,p);p+=8
            n=d[p:p+32].split(b'\0')[0];p+=(len(n)+1+3)&~3
            st[n.decode()]=(mo+off,sz)
        s.st=st
        s.strs=d[st['#Strings'][0]:st['#Strings'][0]+st['#Strings'][1]]
        s.blob=st['#Blob']
        t=st.get('#~') or st['#-']; to=t[0]
        hs=d[to+6]; s.big=d[to+6]
        s.heapsz=d[to+6]
        valid=struct.unpack_from('<Q',d,to+8)[0]
        p=to+24
        rows={}
        for i in range(64):
            if valid>>i&1: rows[i]=struct.unpack_from('<I',d,p);p+=4
        rows={k:v[0] for k,v in rows.items()}
        s.rows=rows
        hf=d[to+6]
        s.si=4 if hf&1 else 2; s.gi=4 if hf&2 else 2; s.bi=4 if hf&4 else 2
        s.tab={}
        def idx(tabs): 
            m=max((rows.get(t,0) for t in tabs),default=0)
            bits=(len(tabs)-1).bit_length()
            return 4 if m>=(1<<(16-bits)) else 2
        def sidx(t): return 4 if rows.get(t,0)>=65536 else 2
        TDOR=[2,1,0x1b];HC=[4,8,0x17];HCA=list(range(22));HFM=[4,8];HDS=[2,6,0x20];HS=[6,0x14,0x17] # approximate
        MDOR=[6,0xA];RS=[0,0x1a,0x23,1];IMPL=[0x26,0x23,0x27];CAT=[0,0,6,0xA,0];TOD=[2,6];MF=[4,6];MR=[2,1,0x1a,6,0x1b]
        HCA=[6,4,1,2,8,9,0xA,0,0xE,0x17,0x14,0x11,0x1a,0x1b,0x20,0x23,0x26,0x27,0x28,0x2a,0x2c,0x2b]
        sch={
         0:[2,('s',),('g',),('g',),('g',)],
         1:[(RS,),('s',),('s',)],
         2:[4,('s',),('s',),(TDOR,),(4,),(6,)],
         4:[2,('s',),('b',)],
         6:[4,2,2,('s',),('b',),(8,)],
         8:[2,2,('s',)],
         9:[(2,),(TDOR,)],
         0xA:[(MR,),('s',),('b',)],
         0xB:[2,(HC,),('b',)],
         0xC:[(HCA,),(CAT,),('b',)],
         0xD:[(HFM,),('b',)],
         0xE:[2,(HDS,),('b',)],
         0xF:[2,4,(2,)],
         0x10:[4,(4,)],
         0x11:[('b',)],
         0x12:[(2,),(0x14,)],
         0x14:[2,('s',),(TDOR,)],
         0x15:[(2,),(0x17,)],
         0x17:[2,('s',),('b',)],
         0x18:[2,(6,),(0x14,0x17)],
         0x19:[(2,),(MDOR,),(MDOR,)],
         0x1a:[('s',)],
         0x1b:[('b',)],
         0x1c:[2,(MF,),('s',),(0x1a,)],
         0x1d:[4,(4,)],
         0x20:[4,2,2,2,2,4,('b',),('s',),('s',)],
         0x21:[4],0x22:[4,4,4],
         0x23:[2,2,2,2,4,('b',),('s',),('s',),('b',)],
         0x24:[4,4,4],0x25:[4,4,4,4],
         0x26:[4,('s',),('b',)],
         0x27:[4,4,('s',),('s',),(IMPL,)],
         0x28:[4,4,('s',),(IMPL,)],
         0x29:[(2,),(2,)],
         0x2a:[2,2,(TOD,),('s',)],
         0x2b:[(MDOR,),('b',)],
         0x2c:[(2,),(TDOR,)],
        }
        # fix HS / HDS codings roughly not needed for our tables; row sizes for tables we skip must still be right
        def sz(item):
            if isinstance(item,int): return item
            if item[0]=='s': return s.si
            if item[0]=='g': return s.gi
            if item[0]=='b': return s.bi
            x=item[0]
            if isinstance(x,list): return idx(x)
            return sidx(x)
        # fix: 0xB uses (HC,)
        s.sch=sch;s.rowsz={}
        for t,cols in sch.items():
            s.rowsz[t]=sum(sz(c) for c in cols); s._cols=None
        s.sz=sz
        # compute table offsets
        for i in sorted(rows):
            if i not in s.rowsz: raise SystemExit('unsupported table 0x%x'%i)
            s.tab[i]=p; p+=s.rowsz[i]*rows[i]
    def r2o(s,rva):
        for n,vs,va,rs,rp in s.secs:
            if va<=rva<va+max(vs,rs): return rva-va+rp
    def S(s,i):
        e=s.strs.index(b'\0',i); return s.strs[i:e].decode('utf-8','replace')
    def row(s,t,n):  # 1-based
        cols=s.sch[t]; o=s.tab[t]+(n-1)*s.rowsz[t]; out=[]
        for c in cols:
            w=s.sz(c)
            out.append(int.from_bytes(s.d[o:o+w],'little')); o+=w
        return out
def coded(v,tabs):
    bits=(len(tabs)-1).bit_length(); return tabs[v&((1<<bits)-1)],v>>bits
TDOR=[2,1,0x1b];RS=[0,0x1a,0x23,1];MR=[2,1,0x1a,6,0x1b];MDOR=[6,0xA]
def info(path):
    m=Meta(path); out={}
    r=m.row(0x20,1) if 0x20 in m.rows else None
    out['assembly']=(m.S(r[7]),'%d.%d.%d.%d'%tuple(r[1:5])) if r else None
    out['runtime']=m.runtime
    out['asmrefs']=[(m.S(x[6]),'%d.%d.%d.%d'%tuple(x[0:4])) for x in (m.row(0x23,i+1) for i in range(m.rows.get(0x23,0)))]
    return m,out
def types(m):
    res=[];nt=m.rows.get(2,0);nm=m.rows.get(6,0)
    for i in range(nt):
        r=m.row(2,i+1); nxt=m.row(2,i+2)[5] if i+1<nt else nm+1
        ext=None
        if r[3]:
            t,ix=coded(r[3],TDOR)
            if t==2 and ix: q=m.row(2,ix); ext=(m.S(q[2])+'.'+m.S(q[1])).lstrip('.')
            elif t==1 and ix: q=m.row(1,ix); ext=(m.S(q[2])+'.'+m.S(q[1])).lstrip('.')
        meths=[]
        for k in range(r[5],nxt):
            mr=m.row(6,k); meths.append((m.S(mr[3]),mr[2],mr[1]))  # name, flags, implflags
        fields=[]
        fs=r[4]; fe=m.row(2,i+2)[4] if i+1<nt else m.rows.get(4,0)+1
        for k in range(fs,fe):
            f=m.row(4,k); fields.append((m.S(f[1]),f[0]))
        res.append(dict(ns=m.S(r[2]),name=m.S(r[1]),flags=r[0],ext=ext,methods=meths,fields=fields))
    return res
def memberrefs(m):
    out=[]
    for i in range(m.rows.get(0xA,0)):
        r=m.row(0xA,i+1); t,ix=coded(r[0],MR); cls=None
        if t==1 and ix: q=m.row(1,ix); cls=(m.S(q[2])+'.'+m.S(q[1])).lstrip('.')
        elif t==2 and ix: q=m.row(2,ix); cls=(m.S(q[2])+'.'+m.S(q[1])).lstrip('.')
        out.append((cls,m.S(r[1])))
    return out
if __name__=='__main__':
    for p in sys.argv[1:]:
        m,o=info(p); print(p,o['assembly'],o['runtime']); [print('   ref',a,b) for a,b in o['asmrefs']]
