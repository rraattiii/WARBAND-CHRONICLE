"""Synthetic prefix and Native record tests. Run after dotnet build."""
import json, subprocess, tempfile
from pathlib import Path
from struct import pack

def string(s):
    b = s.encode()
    return pack('<i', len(b)) + b

header = pack('<4sii', b'WRDR', 1174, 0)
data = (header + string('Slot') + string('René') + pack('<ifQ', 7, 3.5, 900)
        + bytes(36) + pack('<5i', 12, 6, 1, 2, 1257) + bytes(20)
        + string('extra') + bytes(41) + string('Event'))
with tempfile.TemporaryDirectory() as folder:
    path = Path(folder) / 'fixture.sav'
    def check(blob, code, *options):
        path.write_bytes(blob)
        p = subprocess.run(['dotnet','bin/Debug/net10.0/Chronicle.dll',path,*options],capture_output=True)
        assert p.returncode == code and path.read_bytes() == blob, p.stderr
        return p.stdout
    result = json.loads(check(data + b'tail', 0))
    assert (result['player'], result['level'], result['rawCalendar']['year'],
            result['log'], result['bytesParsed']) == ('René',7,1257,'Event',len(data))
    for bad in [b'', data[:-1], header + pack('<i',-1), header + pack('<i',999999),
                bytes(len(data)), b'FAIL' + data[4:]]:
        assert not check(bad, 1)

    # A tiny module exercises non-player stacks without any game files.
    module = Path(folder) / 'Native'
    module.mkdir()
    def table(name, rows=()):
        text = f'fixture\n{len(rows)}\n' + '\n'.join(rows)
        (module / (name + '.txt')).write_text(text, encoding='utf-8')
    for name in ('triggers', 'simple_triggers', 'info_pages', 'scenes',
                 'factions', 'party_templates', 'item_kinds1'):
        table(name)
    table('troops', ['trp_player Player Players 0 16', 'trp_helper Test_Helper Helpers 0 0'])
    table('quests', ['qst_open', 'qst_finished'])

    notes = (string('') + bytes(9)) * 16
    def quest(status, title):
        return pack('<4i', status, -1, 0, 0) + string(title) + bytes(8) + notes + bytes(4)
    def troop(hero):
        stats = bytes(4 + 68) + notes + pack('<Q5i', 16 if hero else 0, 0, 0, 0, 0, 7)
        inventory = pack('<I', 3456) + bytes(12 + 106 * 8 + 32 + 1) if hero else b''
        return stats + inventory + bytes(4)

    # Nine elapsed days cross the March/April boundary in the Native calendar.
    prefix = (header + string('Slot') + string('René') + pack('<ifQ', 7, 216, 21600000)
              + bytes(36 + 20 + 20) + string('') + bytes(41) + string(''))
    before_parties = (prefix + bytes(48 + 9*4 + 3*4) + pack('<i', 2)
                      + quest(0x105, 'Pending') + quest(0x300, 'Done') + bytes(5*4))
    party = (pack('<5i', 1, 1, 1, 0, 0) + string('p_main_party') + string('René')
             + bytes(68) + pack('<i', 3) + pack('<4i', 0, 1, 0, 0)
             + pack('<4i', 1, 4, 2, 0) + pack('<4i', 1, 2, 0, 1)
             + bytes(5) + string('') + bytes(77 + 8) + notes + bytes(4))
    full = (before_parties + party + bytes(2*136) + pack('<3i', 0, 0, 2)
            + troop(True) + troop(False) + bytes(42*4 + 4 + 32))
    args = ('--native', module)
    parsed = json.loads(check(full, 0, *args))
    native = parsed['native']
    assert parsed['bytesParsed'] == len(full)
    assert native['campaignDate'] == '1257-04-01'
    assert native['gold'] == 3456 and native['levelMatchesHeader']
    assert native['partyNameMatchesPlayer'] and native['memberCount'] == 5
    assert native['prisonerCount'] == 2 and native['stacks'][1]['rawWounded'] == 2
    assert [q['id'] for q in native['activeQuests']] == ['qst_open']
    for bad in (full[:-1], full + b'x', before_parties + pack('<i', -1)):
        assert not check(bad, 1, *args)
print('11 synthetic cases passed')
