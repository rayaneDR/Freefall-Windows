"""One local utterance, then release the microphone before acting."""
import sys,os,math,wave,array,tempfile,subprocess,re,collections
from pathlib import Path
sys.stdout.reconfigure(encoding="utf8")
voice=Path(__file__).resolve().parents[1]/"voice"
def hear(stream):
    lead=collections.deque(maxlen=10)
    parts=[]
    voiced=quiet=0
    noise=50
    for n,chunk in enumerate(stream):
        a=array.array('h',chunk)
        level=math.sqrt(sum(x*x for x in a)/max(1,len(a)))
        high=level>max(140,min(1200,noise*3))
        if not parts:
            lead.append(chunk)
            if not high: noise=.94*noise+.06*level
            voiced=voiced+1 if high else 0
            if voiced>=3:parts=list(lead)
            elif n>800:return b''
        else:
            parts.append(chunk)
            quiet=0 if high else quiet+1
            if quiet>=20 or len(parts)>=625:break
    return b''.join(parts)
def microphone():
    import sounddevice as sd
    with sd.RawInputStream(samplerate=16000,channels=1,dtype='int16',blocksize=640) as mic:
        while True:yield bytes(mic.read(640)[0])
def transcribe(pcm,lang):
    if not pcm:return ''
    with tempfile.TemporaryDirectory(prefix='FreefallVoice-') as tmp:
        f=Path(tmp)/'utterance.wav'
        with wave.open(str(f),'wb') as out:
            out.setparams((1,2,16000,0,'NONE','NONE'));out.writeframes(pcm)
        p=subprocess.run([str(voice/'whisper-cli.exe'),'-np','-nt','-t','4','-l',lang,'-m','tiny.bin','-f',str(f)],cwd=voice,stdin=subprocess.DEVNULL,capture_output=True,timeout=48,creationflags=subprocess.CREATE_NO_WINDOW,check=True)
        text=' '.join(p.stdout.decode('utf8','replace').strip().split())
        return '' if re.fullmatch(r'(?i)\[.*?\]|\(.*?\)|thank you[.!]?|thanks for watching[.!]?|شكرا على المشاهدة[.!]?|merci[.!]?',text) else text
if __name__=='__main__':
    if len(sys.argv)>2:
        with wave.open(sys.argv[2],'rb') as src:
            assert src.getframerate()==16000 and src.getnchannels()==1
            pcm=hear(iter(lambda:src.readframes(640),b''))
    else:pcm=hear(microphone())
    print(transcribe(pcm,sys.argv[1]),flush=True)
