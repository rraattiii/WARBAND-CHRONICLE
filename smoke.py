"""Synthetic prefix tests. Run after dotnet build."""
import json, subprocess, tempfile
from pathlib import Path
from struct import pack

def string(s):
    b = s.encode()
    return pack('<i', len(b)) + b

header = pack('<iii', 123, 1174, 1)
data = (header + string('Slot') + string('René') + pack('<ifQ', 7, 3.5, 900)
        + bytes(36) + pack('<5i', 12, 6, 1, 2, 1257) + bytes(20)
        + string('extra') + bytes(41) + string('Event'))
with tempfile.TemporaryDirectory() as folder:
    path = Path(folder) / 'fixture.sav'
    def check(blob, code):
        path.write_bytes(blob)
        p = subprocess.run(['dotnet','bin/Debug/net10.0/Chronicle.dll',path],capture_output=True)
        assert p.returncode == code and path.read_bytes() == blob, p.stderr
        return p.stdout
    result = json.loads(check(data + b'tail', 0))
    assert (result['player'], result['level'], result['rawCalendar']['year'],
            result['log'], result['bytesParsed']) == ('René',7,1257,'Event',len(data))
    for bad in [b'', data[:-1], header + pack('<i',-1), header + pack('<i',999999), bytes(len(data))]:
        assert not check(bad, 1)
print('6 synthetic cases passed')
