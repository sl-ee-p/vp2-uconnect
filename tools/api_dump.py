import sys
sys.path.insert(0, __import__('os').path.expanduser('~/research/vp2/scripts'))
import clr_meta as C
path,want=sys.argv[1],sys.argv[2:]
m,o=C.info(path); print(path,o['assembly'],o['runtime'])
for t in C.types(m):
    full=(t['ns']+'.'+t['name']).lstrip('.')
    if any(full==w or full.endswith('.'+w) or t['name']==w for w in want):
        kind='abstract ' if t['flags']&0x80 else ''
        print('TYPE',full,'| flags=0x%x'%t['flags'],kind,'| extends',t['ext'])
        for n,fl,impl in t['methods']:
            vis=['cc','priv','fam&asm','asm','fam','famorasm','pub'][fl&7]
            print('   M %-34s %s%s%s%s'%(n,vis,' static' if fl&0x10 else '',' virtual' if fl&0x40 else '',' ABSTRACT' if fl&0x400 else ''))
        for n,fl in t['fields']: print('   F',n,hex(fl))
