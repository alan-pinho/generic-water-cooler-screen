import pickle,sys
ins=pickle.load(open('ins.pkl','rb'))
a=int(sys.argv[1],16); b=int(sys.argv[2],16)
for ad,m,o in ins:
    if a<=ad<=b: print(hex(ad),m,o)
