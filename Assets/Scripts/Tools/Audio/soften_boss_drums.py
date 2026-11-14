"""Reduce boss-drum boom and isolated attack peaks without altering the other stems."""
import numpy as np
from scipy.signal import butter,sosfilt
from scipy.ndimage import maximum_filter1d,uniform_filter1d

def soften_boss_drums(drums,rate):
 n=len(drums)
 low=sosfilt(butter(2,180,fs=rate,output='sos'),np.concatenate([drums,drums]),axis=0)[n:]
 shaped=drums-.75*low
 env=maximum_filter1d(np.max(abs(shaped),axis=1),size=max(3,round(.009*rate)),mode='wrap')
 ceiling=.68*max(float(env.max()),1e-12)
 gain=np.minimum(1,ceiling/np.maximum(env,1e-12))**.6
 gain=uniform_filter1d(gain,size=max(3,round(.005*rate)),mode='wrap')
 return shaped*gain[:,None]*10**(-6/20)
