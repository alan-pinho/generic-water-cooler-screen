import struct, sys, time, usb.core, usb.util, libusb_package
dev = usb.core.find(idVendor=0x2A55, idProduct=0x9990, backend=libusb_package.get_libusb1_backend())
usb.util.claim_interface(dev, 0)
def rd(t=300):
    try: return bytes(dev.read(0x81, 512, t))
    except usb.core.USBTimeoutError: return None
tag=0x8000
def cbw(cdb,n,fl):
    global tag; tag+=1
    return struct.pack('<IIIBBB',0x43425355,tag,n,fl,0,16)+cdb.ljust(16,b'\0')
while rd(300) is not None: pass
jpg=open(sys.argv[1],'rb').read()
cdb=bytes([0xCD,0,0,0,0,6,0x30,0,0,0,0,0xDF,1,0xDF,1])
for i in range(int(sys.argv[2]) if len(sys.argv)>2 else 1):
    dev.write(0x01, cbw(cdb,len(jpg),0)); dev.write(0x01, jpg, 2000)
    r=[]; 
    while (p:=rd(100)) is not None: r.append(p.hex())
    if i<3: print('resp', r)
    time.sleep(0.05)
print(jpg[:24].hex())
