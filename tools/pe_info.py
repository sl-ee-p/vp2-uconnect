import sys,struct,re
def pe(path):
    d=open(path,'rb').read()
    if d[:2]!=b'MZ': return {'err':'not MZ'}
    e=struct.unpack_from('<I',d,0x3c)[0]
    if d[e:e+4]!=b'PE\0\0': return {'err':'no PE sig'}
    mach,nsec,ts,_,_,osz,ch=struct.unpack_from('<HHIIIHH',d,e+4)
    opt=e+24
    magic=struct.unpack_from('<H',d,opt)[0]
    sub=struct.unpack_from('<H',d,opt+68)[0]
    maj,mi=struct.unpack_from('<HH',d,opt+40)  # os version
    smaj,smi=struct.unpack_from('<HH',d,opt+48) # subsystem ver
    nrva=struct.unpack_from('<I',d,opt+92)[0]
    dd=[struct.unpack_from('<II',d,opt+96+8*i) for i in range(min(nrva,16))]
    secs=[]
    so=opt+osz
    for i in range(nsec):
        n,vs,va,rs,rp=struct.unpack_from('<8sIIII',d,so+40*i)
        secs.append((n.rstrip(b'\0').decode(),va,vs,rp,rs))
    def r2o(rva):
        for n,va,vs,rp,rs in secs:
            if va<=rva<va+max(vs,rs): return rva-va+rp
    exports=[]
    if dd[0][0]:
        o=r2o(dd[0][0]); 
        _,_,_,_,_,base,nfn,nnm,afn,anm,aord=struct.unpack_from('<IIHHIIIIIII',d,o)
        no=r2o(anm)
        for i in range(nnm):
            nr=struct.unpack_from('<I',d,no+4*i)[0]; so2=r2o(nr)
            exports.append(d[so2:d.index(b'\0',so2)].decode('latin1'))
    imports={}
    if dd[1][0]:
        o=r2o(dd[1][0])
        while True:
            ol,ts_,fc,nr,ft=struct.unpack_from('<IIIII',d,o)
            if nr==0: break
            no=r2o(nr); dll=d[no:d.index(b'\0',no)].decode('latin1')
            t=r2o(ol or ft); names=[]
            while True:
                v=struct.unpack_from('<I',d,t)[0]
                if v==0: break
                if v&0x80000000: names.append('#%d'%(v&0xffff))
                else:
                    io=r2o(v)+2; names.append(d[io:d.index(b'\0',io)].decode('latin1'))
                t+=4
            imports[dll]=names; o+=20
    clr=dd[14] if len(dd)>14 else (0,0)
    return dict(machine=hex(mach),sections=[s[0] for s in secs],subsys=sub,osver=f'{maj}.{mi}',subver=f'{smaj}.{smi}',exports=exports,imports=imports,clr=clr,ts=ts)
if __name__=='__main__':
    for p in sys.argv[1:]:
        print(p); r=pe(p)
        for k,v in r.items():
            print('  ',k,':',v)
