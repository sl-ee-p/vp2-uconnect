import struct,sys,datetime
d=open(sys.argv[1],'rb').read(); pos=16; i=0
U=bytes.fromhex('2aa1b7504346420e80cf8f38ce1ad163')
def t(ts): return (datetime.datetime(1,1,1)+datetime.timedelta(microseconds=ts)).strftime('%H:%M:%S.%f')[:-3]
recs=[]
while pos+24<=len(d):
    olen,ilen,flags,drops,ts=struct.unpack('>IIIIq',d[pos:pos+24]); p=d[pos+24:pos+24+ilen]; pos+=24+ilen
    recs.append((t(ts),flags,p))
for n,(ts,fl,p) in enumerate(recs):
    if U in p:
        print(f"#{n} {ts} {'RX car->phone' if fl&1 else 'TX phone->car'} len={len(p)}")
        for m in range(max(0,n-3),min(len(recs),n+3)):
            ts2,f2,p2=recs[m]; print(f"   #{m} {ts2} {'RX' if f2&1 else 'TX'} {p2[:48].hex()}{'…' if len(p2)>48 else ''}")
        print("   full:",p.hex())
