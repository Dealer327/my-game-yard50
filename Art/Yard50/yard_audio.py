"""Render original, deterministic sound effects for the Yard50 demo (Python 3)."""
from array import array
from math import exp, pi, sin, tanh
from pathlib import Path
from random import Random
import wave

OUT = Path(__file__).resolve().parents[2] / 'Assets/Resources/Yard50/Audio'
OUT.mkdir(parents=True, exist_ok=True)
R = 24000
rng = Random(645)


def bed(duration):
    return [0.] * int(duration*R)


def noise(dst, at, length, gain, low, high, attack=.003):
    slow = fast = 0.
    a, b = (1-exp(-2*pi*f/R) for f in (low, high))
    for i in range(int(length*R)):
        n = rng.uniform(-1, 1)
        fast += b*(n-fast)
        slow += a*(n-slow)
        t = i/R
        dst[(round(at*R)+i) % len(dst)] += gain*(fast-slow)*min(1,t/attack)*exp(-6*t/length)


def ring(dst, at, length, gain, hz, slope=0):
    for i in range(int(length*R)):
        t = i/R
        dst[(round(at*R)+i) % len(dst)] += gain*sin(2*pi*t*(hz+slope*t*.5))*min(1,t*1100)*exp(-6*t/length)


def export(name, *channels):
    signal = array('h', (int(31000*tanh(v)) for frame in zip(*channels) for v in frame))
    assert max(signal) > 500 and min(signal) < -500
    with wave.open(str(OUT/(name+'.wav')), 'wb') as wav:
        wav.setparams((len(channels), 2, R, 0, 'NONE', ''))
        wav.writeframes(signal.tobytes())
    print(name, len(channels[0])/R, max(signal))


# Wind through foliage, with overlapping gusts and isolated drips off the roof.
left, right = bed(24), bed(24)
for channel in (left, right):
    for j in range(24):
        noise(channel, j, 9, rng.uniform(.35,.85), 55, 345, 1.25)
        noise(channel, j+.5, 7, rng.uniform(.018,.095), 900, 5700, .85)
for j in range(90):
    start, pan, amp = rng.random()*24, rng.random(), rng.uniform(.03,.17)
    hz = rng.uniform(530,1720)
    for channel, vol in ((left,1-pan), (right,pan)):
        gain = (.23+.77*vol)*amp
        ring(channel,start,.21,gain,hz,4900)
        noise(channel,start,.12,gain*1.4,2200,7200)
        ring(channel,start+.055,.15,gain*.32,hz*.69,2100)
export('Birches',left,right)

for j in range(5):
    step = bed(.46)
    noise(step,0,.34,1.85,42,265)
    noise(step,.044,.27,.54,270,1950,.015)
    ring(step,.009,.23,.17,104+j*6,-190)
    for k in range(21):
        noise(step,rng.uniform(0,.144),rng.uniform(.015,.071),rng.uniform(.06,.28),1100,7700)
    export('Step'+str(j),step)

cloth = bed(.55)
noise(cloth,0,.5,.52,160,2500,.055)
noise(cloth,.08,.4,.24,850,6700,.046)
export('Cloth',cloth)

thud = bed(.7)
noise(thud,0,.55,2.6,36,275)
ring(thud,0,.42,.38,96,-143)
noise(thud,.044,.48,.69,500,4500)
export('Landing',thud)

pop = bed(.86)
for t, amp in ((0,1),(.078,.19),(.142,.12),(.21,.07)):
    noise(pop,t,.105,amp*2.3,590,9800,.0006)
    noise(pop,t,.58,amp*3.5,55,620)
    ring(pop,t,.22,amp*.57,150,-530)
export('Arcade',pop)

click = bed(.23)
for t, amp in ((0,1),(.052,.56)):
    noise(click,t,.115,amp,660,6200,.001)
    ring(click,t,.12,.34*amp,514,-310)
    ring(click,t,.099,.13*amp,2590)
export('Click',click)

breath = bed(1.95)
phase = 0
for i in range(len(breath)):
    t = i/R
    phase += 2*pi*(94-21*t+4*sin(11*t)+rng.uniform(-11,11))/R
    breath[i] = sum(sin(h*phase)/h for h in (1,2,4,5,8))*sin(pi*t/1.95)**2*(.22+.055*sin(27*t))
noise(breath,0,1.94,1.15,170,1600,.39)
export('Breath',breath)
