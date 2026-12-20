"""Shared constants and process containment for desk.py."""
import os
import re
import secrets
import socket
import subprocess as sp
import sys
import tempfile
import time
import threading
from pathlib import Path
import win32api
import win32job

ROOT = Path(__file__).resolve().parents[1]
DESKTOP = ROOT / 'bin' / 'freefall-desktop.exe'
CLIENT = DESKTOP if DESKTOP.exists() else ROOT / 'bin' / 'freefall-windows.exe'
KEYS = {'deepseek':'DEEPSEEK_API_KEY','openai':'OPENAI_API_KEY', 'anthropic':'ANTHROPIC_API_KEY',
        'gemini':'GEMINI_API_KEY', 'openrouter':'OPENROUTER_API_KEY'}
LOCAL = {'ollama', 'lmstudio', 'shortcuts', 'demo'}
sys.stdout.reconfigure(encoding='utf-8', errors='replace', line_buffering=True)
sys.stdin.reconfigure(encoding='utf-8')

def job_scope():
    # If the launcher or helper exits, neither the server nor the input client survives.
    job = win32job.CreateJobObject(None, '')
    cls = win32job.JobObjectExtendedLimitInformation
    limits = win32job.QueryInformationJobObject(job, cls)
    limits['BasicLimitInformation']['LimitFlags'] |= win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    win32job.SetInformationJobObject(job, cls, limits)
    win32job.AssignProcessToJobObject(job, win32api.GetCurrentProcess())
    return job

