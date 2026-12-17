import re,sys,json,html
from html.parser import HTMLParser
class TextGrab(HTMLParser):
    def __init__(s): super().__init__(); s.out=[]; s.links=[]; s.skip=0; s.imgs=[]
    def handle_starttag(s,t,a):
        a=dict(a)
        if t in('script','style'): s.skip+=1
        if t=='br': s.out.append('\n')
        if t in('p','div','li','blockquote'): s.out.append('\n')
        if t=='a' and a.get('href'): s.links.append(a['href'])
        if t=='img': s.imgs.append(a.get('src') or a.get('data-url') or '')
        if t=='img' and a.get('alt'): s.out.append(a['alt'] if len(a['alt'])<4 else '[img:%s]'%a['alt'])
    def handle_endtag(s,t):
        if t in('script','style'): s.skip-=1
        if t in('p','div','li','blockquote'): s.out.append('\n')
    def handle_data(s,d):
        if not s.skip: s.out.append(d)
def clean(frag):
    g=TextGrab(); g.feed(frag); t=html.unescape(''.join(g.out)); t=re.sub(r'[ \t\xa0]+',' ',t); t=re.sub(r'\n\s*\n+','\n',t).strip(); return t,g.links,g.imgs
def parse(path):
    h=open(path,encoding='utf-8',errors='replace').read()
    parts=re.split(r'(?=<article class="message message--post)',h)[1:]
    posts=[]
    for p in parts:
        # cut at end of this article
        e=p.find('</article>'); p=p[:e] if e>0 else p
        au=re.search(r'data-author="([^"]*)"',p); pid=re.search(r'id="js-post-(\d+)"',p)
        num=re.search(r'<a href="[^"]*post-(\d+)"[^>]*>\s*#?\s*([\d.,]+)\s*</a>',p)
        dt=re.search(r'<time[^>]*class="u-dt"[^>]*datetime="([^"]+)"[^>]*data-timestamp="(\d+)"',p) or re.search(r'<time[^>]*datetime="([^"]+)"',p)
        veh=re.search(r'ca-c27-postbit-vehicle__badge">.*?<span title="([^"]*)"',p,re.S)
        vehx=re.findall(r'ca-c27-postbit-vehicle__[a-z]+[^>]*>\s*([^<]{2,80})<',p)
        bb=re.search(r'<div class="bbWrapper">(.*?)</div>\s*(?:<div class="js-selectToQuote|</article|$)',p,re.S)
        body=bb.group(1) if bb else ''
        # separate quoted blocks
        quotes=re.findall(r'<blockquote.*?</blockquote>',body,re.S)
        main=re.sub(r'<blockquote.*?</blockquote>','',body,flags=re.S)
        qtxt=[clean(q)[0] for q in quotes]
        txt,links,imgs=clean(main)
        att=re.findall(r'href="(/attachments/[^"]+)"',p)
        field=re.findall(r'<dt>([^<]+)</dt>\s*<dd>\s*(.*?)</dd>',p,re.S)
        field=[(a,clean(b)[0]) for a,b in field]
        posts.append(dict(author=au.group(1) if au else None,pid=pid.group(1) if pid else None,num=num.group(2) if num else None,
            permalink_id=num.group(1) if num else None,datetime=dt.group(1) if dt else None,vehicle_badge=veh.group(1) if veh else None,
            postbit_fields=field,text=txt,quoted=qtxt,links=[l for l in links if 'clubalfa' not in l or '/goto/' in l or '/threads/' in l][:12],attachments=att,imgs=[i for i in imgs if 'smilie' not in i and 'avatar' not in i][:6]))
    return posts
if __name__=='__main__':
    P=parse(sys.argv[1]); json.dump(P,open(sys.argv[2],'w'),ensure_ascii=False,indent=1); print(len(P),'posts')
    for q in P: print(q['num'],q['pid'],q['datetime'],q['author'],'|',q['vehicle_badge'],'|',len(q['text']),'chars')
