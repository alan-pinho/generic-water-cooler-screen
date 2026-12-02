import struct, io, time, usb.core, usb.util, libusb_package
from PIL import Image, ImageDraw
dev = usb.core.find(idVendor=0x2A55, idProduct=0x9990, backend=libusb_package.get_libusb1_backend())
usb.util.claim_interface(dev, 0)
def rd(t=300):
    try: return bytes(dev.read(0x81, 512, t))
    except usb.core.USBTimeoutError: return None
tag=0x7000
def cbw(cdb,n,fl):
    global tag; tag+=1
    return struct.pack('<IIIBBB',0x43425355,tag,n,fl,0,16)+cdb.ljust(16,b'\0')
# sync: send query, read until our CSW
for attempt in range(5):
    while rd(500) is not None: pass
    dev.write(0x01, cbw(bytes([0xCD,0,0,0,0,3]),5,0x80))
    got=[]
    while True:
        p=rd(500)
        if p is None: break
        got.append(p.hex())
    print('sync', hex(tag), got)
    if got and got[-1].startswith('55534253'+struct.pack('<I',tag).hex()): break
img=Image.new('RGB',(480,480),(255,0,0)); ImageDraw.Draw(img).ellipse((100,100,380,380),fill=(255,255,255))
b=io.BytesIO(); img.save(b,'JPEG',quality=75); jpg=b.getvalue(); print('jpg',len(jpg))
cdb=bytes([0xCD,0,0,0,0,6,0x30,0,0,0,0,0xDF,1,0xDF,1])
dev.write(0x01, cbw(cdb,len(jpg),0)); print('frame tag', hex(tag))
print('after cbw:', rd(300))
sent=0
for i in range(0,len(jpg),512):
    try: sent+=dev.write(0x01, jpg[i:i+512], 500)
    except usb.core.USBTimeoutError: print('stall at', i); break
    p=rd(5)
    if p: print('resp at',i,p.hex())
print('sent',sent); print('csw', [ (rd(500) or b'').hex() for _ in range(3)])
