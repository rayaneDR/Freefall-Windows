"""The launcher owns one loopback service, shared by successive tasks for the same model."""
import os,sys,tempfile,secrets,socket,time,re,json,subprocess as sp,queue,threading,runpy
from pathlib import Path
S=Path(__file__).resolve().parent
support=runpy.run_path(str(S/'session.py'))
CLIENT=support['CLIENT']
KEYS=support['KEYS']
LOCAL=support['LOCAL']
inputs=queue.Queue()
def read_input():
    for line in sys.stdin:
        inputs.put(line.rstrip('\r\n'))
    inputs.put(None)
def log(s):
    print(s,flush=True)
class Cancel(Exception):pass
def take():
    line=inputs.get()
    if line is None or line=='EXIT': raise SystemExit
    if line=='STOP': raise Cancel()
    return line
class Service:
    proc=None
    signature=None
    def close(self):
        if self.proc is None:return
        self.proc.stdin.close()
        try:self.proc.wait(2)
        except sp.TimeoutExpired:self.proc.kill();self.proc.wait()
        self.proc=None
        self.stderr.close()
        self.signature=None
    def start(self,folder,vendor,model,key,live):
        signature=(vendor,model,key,live)
        if self.proc is not None and self.proc.poll() is None and signature==self.signature:return
        self.close()
        if vendor not in LOCAL and vendor not in KEYS and vendor!='chatgpt':raise ValueError('Unknown provider.')
        if vendor in KEYS and not key:raise ValueError('Enter your API key in Models.')
        if vendor not in ('demo','shortcuts','chatgpt') and not re.fullmatch(r'[\w.+@/:-]{1,180}',model):raise ValueError('Check the model ID in Settings.')
        spec='fake:'+vendor if vendor in ('shortcuts','demo') else vendor+':'+model
        self.opts=dict(cwd=folder,creationflags=sp.CREATE_NO_WINDOW)
        env={k:v for k,v in os.environ.items() if k.upper() in ('SYSTEMROOT','WINDIR','TEMP','TMP','COMSPEC','SYSTEMDRIVE','PROCESSOR_ARCHITECTURE','NUMBER_OF_PROCESSORS')}
        env.update(USERPROFILE=folder,HOME=folder,APPDATA=folder,LOCALAPPDATA=folder,PATH=os.path.join(env['SYSTEMROOT'],'System32'),
            FREEFALL_PROVIDER=spec,FREEFALL_DECIDER='local',FREEFALL_STT='whisper-local',FREEFALL_CONFIRMATIONS='true',FREEFALL_RUNS_DIR=os.path.join(folder,'runs'))
        if vendor=='shortcuts':
            fallback=Path(folder)/'unsupported.txt'
            fallback.write_text('say "That command needs a vision model."\ndone "No matching shortcut"\n')
            env['FREEFALL_FAKE_SCRIPT_FILE']=str(fallback)
        with socket.socket() as sock:
            sock.bind(('127.0.0.1',0))
            port=sock.getsockname()[1]
        url='ws://127.0.0.1:%d/v1/session'%port
        env.update(FREEFALL_OWNER_TOKEN=secrets.token_hex(32),FREEFALL_OWNER_BRAIN=url)
        child=dict(env,FREEFALL_EXIT_WITH_APP='1')
        if live:
            child.update(FF_AUDIO_SESSION='1', FREEFALL_LIVE_PROVIDER={'openai':'openai-realtime:gpt-realtime','gemini':'gemini-live:gemini-live-1'}[vendor],
                         FREEFALL_STT='openai:gpt-4o-mini-transcribe' if vendor=='openai' else 'gemini:gemini-3.1-flash-lite')
        if vendor in KEYS:child[KEYS[vendor]]=key
        if vendor=='chatgpt':
            child['FF_WINDOWS_PROFILE']=os.environ['USERPROFILE']
            child['ProgramFiles']=os.environ['ProgramFiles']
            child['ProgramData']=os.environ['ProgramData']
        self.stderr=tempfile.TemporaryFile()
        self.proc=sp.Popen([sys.executable,'-I','-B',str(S/'apple_brain.py'),'serve','--host','127.0.0.1','--port',str(port),'--only-named-hosted'],env=child,stdin=sp.PIPE,stdout=self.stderr,stderr=sp.STDOUT,**self.opts)
        self.client=[str(CLIENT),'--brain',url]
        self.env=env
        start=time.monotonic()
        while True:
            if self.proc.poll()!=None:
                self.stderr.seek(0)
                raise RuntimeError(self.stderr.read().decode('utf8','replace').strip().splitlines()[-1][:400])
            if time.monotonic()-start>65:raise RuntimeError('Freefall could not start its local service.')
            try:
                with socket.create_connection(('127.0.0.1',port),timeout=.15):break
            except OSError:time.sleep(.07)
        probe=sp.run(self.client+['--fake'],env=env,stdin=sp.DEVNULL,stdout=sp.PIPE,stderr=sp.STDOUT,encoding='utf8',errors='replace',timeout=25,**self.opts)
        self.disclosure=next((l for l in probe.stdout.splitlines() if l.startswith(('hosted services:', 'hosted services the brain sends screen, text or audio to:'))),None)
        if probe.returncode or not self.disclosure or 'brain verified:' not in probe.stdout:
            raise RuntimeError('Unable to verify the new service. '+probe.stdout[-280:])
        if (vendor in LOCAL)!=self.disclosure.startswith('hosted services: none'):
            raise RuntimeError('Unexpected recipients. '+self.disclosure)
        self.signature=signature
    def run(self,folder,request):
        vendor,model,mode,app,task,key=request[:6]
        live=len(request)==7 and request[-1]=='live'
        if live and (vendor not in ('openai','gemini') or app=='Entire display' or mode=='drive'):
            raise ValueError('Live needs Gemini or OpenAI, a single app and a non-Drive mode.')
        if mode not in ('dry-run','guide','background','drive') or not task or len(task)>4000: raise ValueError('Enter a valid task.')
        if vendor=='demo' and mode!='dry-run': raise ValueError('Demo runs in Dry-run only.')
        full=app=='Entire display'
        pc=full and mode=='drive' and len(request)==7 and request[6] in ('pc0','pc1','pc2') and vendor!='demo'
        if full and not pc and mode not in ('guide','dry-run'): raise ValueError('Pick one open app to use Background or Drive.')
        if vendor!='demo' and (not app or app.startswith('-') or re.search(r'[\\/:*?"<>|\r\n]',app)):raise ValueError('Choose one open app.')
        if vendor=='shortcuts':
            from freefall import instant
            if instant.match(task,platform='windows',app=app) is None:
                raise ValueError('That task needs a vision model. Try “scroll down” or “type hello” in Offline commands.')
        if not pc and mode=='drive' and vendor in ('demo','shortcuts'):raise ValueError('Pick a vision model first.')
        self.start(folder,vendor,model,key,live)
        args=self.client+['--seconds','360','--mode','dry-run' if mode=='drive' else mode,'--text',task]
        if vendor=='demo':args+=['--fake']
        else:
            log('SHARE? '+self.disclosure)
            if take()!='ALLOW':raise Cancel()
            if self.proc.poll()!=None:raise RuntimeError('The selected service is no longer running.')
            if not full:args+=['--private',app]
            args+=['--yes']
            if mode=='drive':args.insert(1,'--desktop-drive')
        proc=sp.Popen(args,env=dict(self.env,FREEFALL_DESKTOP='1',FF_WORKSPACE='approved' if pc else '',FF_SPEED=request[6][-1] if pc else '1',FF_WINDOWS_LIVE='1' if live else '0'),stdin=sp.PIPE,stdout=sp.PIPE,stderr=sp.STDOUT,encoding='utf-8',errors='replace',**self.opts)
        def output():
            for line in proc.stdout:
                log('> '+(line.replace(key,'[hidden]') if key else line).rstrip())
        thread=threading.Thread(target=output,daemon=True)
        thread.start()
        try:
            while proc.poll() is None:
                try:msg=inputs.get(timeout=.05)
                except queue.Empty:continue
                if msg is None or msg=='EXIT':raise SystemExit
                if msg=='STOP':
                    try:proc.stdin.write('STOP\n');proc.stdin.flush()
                    except OSError:pass
                    raise Cancel()
                if re.fullmatch(r'(ALLOW|DENY) [a-f0-9]{64}',msg):
                    proc.stdin.write(msg+'\n');proc.stdin.flush()
            return proc.wait()
        finally:
            proc.stdin.close()
            try:proc.wait(3)
            except sp.TimeoutExpired:proc.kill();proc.wait()
            thread.join(2)
            if live:self.close()
if __name__=='__main__':
    job=support['job_scope']()
    threading.Thread(target=read_input,daemon=True).start()
    service=Service()
    with tempfile.TemporaryDirectory(prefix='Freefall-',ignore_cleanup_errors=True) as folder:
        try:
            while True:
                key=''
                try:
                    row=take()
                    if row=='RESET':service.close();continue
                    if not row.startswith('TASK '):continue
                    request=json.loads(row[5:])
                    key=request[5]
                    rc=service.run(folder,request)
                except Cancel:rc=3
                except Exception as e:
                    service.close()
                    msg=str(e)
                    log('Freefall could not finish. '+(msg.replace(key,'[hidden]') if key else msg))
                    rc=1
                log('RESULT '+str(rc))
        finally:service.close()
