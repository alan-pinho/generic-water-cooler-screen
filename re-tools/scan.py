import pefile, capstone, sys
pe=pefile.PE(sys.argv[1]); base=pe.OPTIONAL_HEADER.ImageBase
txt=[s for s in pe.sections if s.Name.startswith(b'.text')][0]
code=txt.get_data(); va=base+txt.VirtualAddress
md=capstone.Cs(capstone.CS_ARCH_X86,capstone.CS_MODE_32)
md.skipdata=True
ins=list(md.disasm(code,va))
import pickle
pickle.dump([(i.address,i.mnemonic,i.op_str) for i in ins],open(sys.argv[2],'wb'))
for i,x in enumerate(ins):
    if any(k in x.op_str for k in ('0x2a55','0x9990')):
        print(hex(x.address),x.mnemonic,x.op_str)
