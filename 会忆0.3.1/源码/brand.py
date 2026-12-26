from PIL import Image,ImageDraw
def make(n):
    im=Image.new("RGBA",(n,n))
    c=ImageDraw.Draw(im)
    def pts(a):return tuple(round(x*n/256) for x in a)
    def rect(a,r,col): c.rounded_rectangle(pts(a),radius=round(r*n/256),fill=col)
    rect((6,6,250,250),61,'#fafafa')
    rect((11,11,245,245),57,'#131313')
    rect((47,48,209,183),42,'#ffffff')
    c.polygon([pts(t) for t in [(84,178),(120,178),(84,213)]],fill="white")
    for x,y,h in [(75,102,30),(99,78,75),(123,91,49),(147,71,74),(171,98,32)]:
        rect((x,y,x+11,y+h),6,'#121212' if x<160 else '#686868')
    return im
im=make(1536)
im.save("brand.ico",format="ICO",sizes=[(n,n) for n in (16,20,24,32,40,48,64,96,128,256)])
im.resize((256,256),Image.Resampling.LANCZOS).save("../构建/品牌.png")