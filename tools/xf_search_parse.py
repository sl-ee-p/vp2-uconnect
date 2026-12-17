import re,html,sys
def rows(path):
    h=open(path,encoding='utf-8',errors='replace').read()
    t=re.search(r'<title>(.*?)</title>',h,re.S)
    out=[]
    for r in re.findall(r'<li class="block-row[^>]*>.*?</li>',h,re.S):
        a=re.search(r'class="contentRow-title"[^>]*>\s*<a href="([^"]+)"[^>]*>(.*?)</a>',r,re.S)
        sn=re.search(r'class="contentRow-snippet">(.*?)</div>',r,re.S)
        au=re.findall(r'data-author="([^"]+)"|class="username[^"]*"[^>]*>([^<]+)<',r)
        dt=re.search(r'datetime="([^"]+)"',r)
        out.append(dict(url=a.group(1) if a else '',title=html.unescape(re.sub('<[^>]+>','',a.group(2))).strip() if a else '',
          snip=html.unescape(re.sub(r'\s+',' ',re.sub('<[^>]+>','',sn.group(1)))).strip() if sn else '',
          who=[x[0] or x[1] for x in au][:1],dt=dt.group(1)[:16] if dt else ''))
    msg=re.search(r'class="blockMessage[^"]*"[^>]*>(.*?)</div>',h,re.S)
    return (html.unescape(t.group(1)).strip() if t else None), out, (html.unescape(re.sub(r'\s+',' ',re.sub('<[^>]+>','',msg.group(1)))).strip() if msg else None), len(h)
if __name__=='__main__':
    t,o,m,n=rows(sys.argv[1]); print('title:',t,'| size',n,'| blockMessage:',m,'|',len(o),'rows')
    for r in o: print('-',r['url'],'|',r['title'][:45],'|',r['who'],'|',r['dt'],'|',r['snip'][:230])
