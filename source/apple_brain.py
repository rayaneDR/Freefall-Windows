"""Native Windows bootstrap for the original application service."""
import os,sys,subprocess,functools
from pathlib import Path

@functools.lru_cache
def signed_codex():
    """Use only the verified Microsoft Store package. Never search cwd or PATH."""
    ps=Path(os.environ['SystemRoot'])/'System32/WindowsPowerShell/v1.0/powershell.exe'
    check=r'''
$ErrorActionPreference='Stop'
$env:PSModulePath="$PSHOME\Modules"
$p=Get-AppxPackage -Name OpenAI.Codex | Where-Object { $_.PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0' -and $_.Status -eq 'Ok' } | Select-Object -First 1
if(!$p){exit 2}
$exe=Join-Path $p.InstallLocation 'app\resources\codex.exe'
$s=Get-AuthenticodeSignature -LiteralPath $exe
if($s.Status -ne 'Valid' -or $s.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'OpenAI OpCo, LLC'){exit 3}
[Console]::WriteLine($exe)
'''
    try:
        result=subprocess.run([str(ps),'-NoProfile','-NonInteractive','-Command',check],
            capture_output=True,stdin=subprocess.DEVNULL,timeout=25,creationflags=subprocess.CREATE_NO_WINDOW)
        if not result.returncode:
            filename=Path(result.stdout.decode().strip())
            if filename.is_absolute() and filename.is_file() and filename.resolve()==filename and filename.name=='codex.exe':
                return str(filename)
    except (OSError,subprocess.SubprocessError,UnicodeError):pass
    return None

def init_codex():
    from freefall.providers import chatgpt as g
    exe=signed_codex()
    if not exe: raise RuntimeError('Open the signed Codex app from Microsoft Store, sign in with ChatGPT, then try again.')
    def env(program,*args,**kwargs):
        if program!=exe:raise RuntimeError('Unexpected CLI path.')
        safe={k:os.environ[k] for k in ('SYSTEMROOT','WINDIR','TEMP','TMP','SYSTEMDRIVE','COMSPEC') if k in os.environ}
        home=Path(os.environ['FF_WINDOWS_PROFILE'])
        safe.update(USERPROFILE=str(home),HOME=str(home),CODEX_HOME=str(home/'.codex'),
            APPDATA=str(home/'AppData/Roaming'),LOCALAPPDATA=str(home/'AppData/Local'),
            PATH=os.pathsep.join((str(Path(exe).parent),str(Path(safe['SYSTEMROOT'])/'System32'))))
        return safe
    # The upstream CLI adapter assumes POSIX uid semantics. Windows uses package identity
    # plus Authenticode for this process. Keep the original app-server tool restrictions.
    g.find_codex=lambda *args,**kwargs:exe
    g.child_env=env
    return g,exe

def windows_live():
    import asyncio
    import sounddevice as sd
    from freefall import server
    class AudioSession(server.Session):
        source=sink=None
        async def live_start(self,provider=None,speak=False):
            if not self.owner or not self.private_capture or not self.target_app or provider is not None:
                raise ValueError('Live requires the verified private app.')
            if self.live is not None:return
            await super().live_start(None,speak=speak)
            if self.live is None:return
            loop=asyncio.get_running_loop()
            agent=self.live
            def incoming(block,frames,timing,status):
                if self.live is agent and self.source is not None:
                    loop.call_soon_threadsafe(agent.feed_audio,bytes(block))
            try:
                if speak:
                    self.sink=sd.RawOutputStream(samplerate=24000,channels=1,dtype='int16')
                    self.sink.start()
                self.source=sd.RawInputStream(samplerate=24000,channels=1,dtype='int16',blocksize=960,callback=incoming)
                self.source.start()
            except Exception:
                await self.live_stop(notify=False)
                await self.emit('live.state',on=False,provider=self.cfg.live_provider,error='Windows could not open your microphone or speaker at 24 kHz.')
        async def emit_media(self,kind,payload):
            if kind==3 and self.sink is not None and payload:
                await asyncio.to_thread(self.sink.write,payload)
            else:await super().emit_media(kind,payload)
        def close_audio(self):
            for name in ['source','sink']:
                device=getattr(self,name)
                setattr(self,name,None)
                if device is not None:
                    try:device.abort();device.close()
                    except Exception:pass
        async def live_stop(self,*args,**kwargs):
            self.close_audio()
            await super().live_stop(*args,**kwargs)
        async def close(self):
            self.close_audio()
            await super().close()
    server.Session=AudioSession

if __name__=='__main__':
    if '--check' in sys.argv:
        os.environ['FF_WINDOWS_PROFILE']=os.environ['USERPROFILE']
        g,exe=init_codex()
        print('Verified package. Login type:',g.login_status(exe))
        print('Tool restrictions supported:',bool(g.launch_argv(exe)))
    else:
        if os.getenv('FF_AUDIO_SESSION')=='1':windows_live()
        if os.environ.get('FREEFALL_PROVIDER','').startswith('chatgpt:'):
            init_codex()
        from freefall.cli import main
        sys.exit(main())
