import struct, zlib, math
pack=lambda *x:struct.pack(*x)
def chunk(name,data):return pack('>I',len(data))+name+data+pack('>I',zlib.crc32(name+data))
def pixel(x,y):
 if math.hypot(max(0,abs(x-64)-35),max(0,abs(y-64)-35))>28:return (0,0,0,0)
 for i,h in enumerate((10,22,34,18,8)):
  if math.hypot(x-(24+20*i),max(0,abs(y-(62+(2 if i==0 else 0)))-h))<=6:return (255,207,99,255) if i==4 else (179,255,211,255)
 return (12,68+int((1-y/128)*38),61+int((1-y/128)*24),255)
def png(n):
 data=bytearray()
 for y in range(n):
  data.append(0)
  for x in range(n):
   subs=[pixel((x+i*.5+.25)*128/n,(y+j*.5+.25)*128/n) for i in range(2) for j in range(2)]
   data.extend(sum(k)//4 for k in zip(*subs))
 return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',pack('>IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(data,9))+chunk(b'IEND',b'')
sizes=[16,24,32,48,64,128,256];body=b'';head=pack('<HHH',0,1,len(sizes))
for n in sizes:
 p=png(n);head+=pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(p),6+16*len(sizes)+len(body));body+=p
open('brand.ico','wb').write(head+body)
