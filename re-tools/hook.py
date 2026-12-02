"""Captura o tráfego USB do programa original (WebBrowserV22Port2020.exe) com Frida.

Uso: python hook.py <caminho do WebBrowserV22Port2020.exe> <segundos>
Grava cada transferência bulk em usblog.txt (os 3 primeiros quadros inteiros).
"""
import frida, sys, time, os

if len(sys.argv) != 3:
    sys.exit(__doc__)
exe, seconds = sys.argv[1], int(sys.argv[2])
log = open('usblog.txt', 'w')
n = [0]


def on(msg, data):
    if msg['type'] != 'send':
        log.write(repr(msg) + '\n')
        return
    p = msg['payload']
    n[0] += 1
    log.write(f"{time.perf_counter():.4f} {p} {data.hex() if data else ''}\n")
    log.flush()


pid = frida.spawn(exe, cwd=os.path.dirname(exe))
s = frida.attach(pid)
sc = s.create_script(open(os.path.join(os.path.dirname(__file__), 'hook.js')).read())
sc.on('message', on)
sc.load()
frida.resume(pid)
time.sleep(seconds)
print('events', n[0])
