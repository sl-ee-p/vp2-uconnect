import sys
def varint(b,i):
    v=0;s=0
    while True:
        c=b[i];i+=1;v|=(c&0x7f)<<s;s+=7
        if not c&0x80:return v,i
def parse(b):
    i=0;out=[]
    while i<len(b):
        tag,i=varint(b,i);assert tag==0x0a,hex(tag)
        ln,i=varint(b,i);m=b[i:i+ln];i+=ln
        j=0;k=val=None
        while j<len(m):
            t,j=varint(m,j)
            if t==0x08:k,j=varint(m,j)
            elif t==0x12:
                l,j=varint(m,j);val=m[j:j+l].decode('utf-8','replace');j+=l
            else:raise SystemExit('unexpected tag %x'%t)
        out.append((k,val))
    return out
for p in sys.argv[1:]:
    print(p.split('/')[-1],parse(open(p,'rb').read()))
