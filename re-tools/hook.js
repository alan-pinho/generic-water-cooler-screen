// Frida: intercepta libusb_bulk_transfer, compilada dentro do WebBrowserV22Port2020.exe
// (RVA 0x6360; o executável tem ASLR, então soma à base do módulo).
// Assinatura: (handle, endpoint, buffer, tamanho, &transferidos, timeout).
const m = Process.enumerateModules()[0];
const bulkTransfer = m.base.add(0x6360);
send({ mod: m.name, base: m.base.toString() });

let fullFramesSent = 0;
const FULL_FRAMES = 3; // os primeiros quadros JPEG vão inteiros no log; o resto só o começo

Interceptor.attach(bulkTransfer, {
  onEnter(a) {
    this.ep = a[1].toInt32() & 0xff;
    this.buf = a[2];
    this.len = a[3].toInt32();
    this.transferred = a[4];
    this.timeout = a[5].toInt32();
    if (!(this.ep & 0x80)) {
      const full = this.len > 31 && fullFramesSent++ < FULL_FRAMES;
      send({ d: 'OUT', ep: this.ep, len: this.len, to: this.timeout },
        this.buf.readByteArray(full ? this.len : Math.min(this.len, 64)));
    }
  },
  onLeave(ret) {
    const got = this.transferred.isNull() ? -1 : this.transferred.readS32();
    if (this.ep & 0x80)
      send({ d: 'IN', ep: this.ep, len: this.len, ret: ret.toInt32(), got },
        got > 0 ? this.buf.readByteArray(Math.min(got, 64)) : null);
    else
      send({ d: 'OUTdone', ret: ret.toInt32(), got });
  },
});
