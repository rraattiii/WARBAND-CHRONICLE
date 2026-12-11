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
    table('troops', ['trp_player Player Players 0 16', 'trp_helper Test_Helper Helpers 0 0',
                     'trp_watchman Merc Mercs 0 1024', 'trp_mercenaries_end End End 0 0',
                     'trp_npc1 Companion Companions 0 1040', 'trp_kingdom_1_lord Lord Lords 0 16',
                     'trp_kingdom_1_pretender Claimant Claimants 0 16'])
    # The progress byte, lifecycle and outcome flags are independent.
    quests = [
        ('qst_open', 0x105, 'active'),
        ('qst_finished', 0x300, 'finished'),
        ('qst_success', 0x1603, 'completedSuccessfully'),
        ('qst_failure', 0x1a00, 'failed'),
        ('qst_clear', 0, 'unmarked'),
        ('qst_inconsistent', 0x1e00, 'conflicting'),
        ('qst_pending', 0x1500, 'active'),
        ('qst_neutral', 0x1000, 'concluded'),
        ('qst_progress_only', 0x37, 'unmarked'),
        ('qst_unknown', 0x2000, 'unknown'),
    ]
    table('quests', [key for key, _, _ in quests])

    notes = (string('') + bytes(9)) * 16
    def quest(key, status):
        journal = {0: 'Yesterday', 2: 'Visit the café', 7: 'Optional note'} if key == 'qst_open' else {}
        entries = b''.join(string(journal.get(i, '')) + bytes(9) for i in range(16))
        return (pack('<4i', status, -1, 0, 0) + string(key) + string('Template {s9}')
                + string('') + entries + bytes(4))
    def troop(flags, level):
        if not flags & 16:
            return bytes(4 + 68) + notes + pack('<Q5i', flags, 0, 0, 0, 0, level) + bytes(4)
        slots = pack('<i', 9) + bytes(7 * 8) + pack('<2q', 76, 12)
        skills = bytearray(24)
        skills[0] = 0x34    # Leadership 3, trade 4.
        skills[18] = 0x52   # Ironflesh 2, next skill 5.
        stats = pack('<4i', 11, 8, 6, 10) + bytes(7 * 4) + skills
        hero_data = pack('<Q5iIifi', flags, 0, 0, 0, 0, level, 3456, 900, 27.5, 0)
        return slots + stats + notes + hero_data + bytes(106 * 8 + 32 + 1 + 4)

    # Nine elapsed days cross the March/April boundary in the Native calendar.
    prefix = (header + string('Slot') + string('René') + pack('<ifQ', 7, 233.75, 23375000)
              + bytes(36 + 20 + 20) + string('') + bytes(41) + string(''))
    before_parties = (prefix + bytes(48 + 9*4 + 3*4) + pack('<i', len(quests))
                      + b''.join(quest(key, status) for key, status, _ in quests) + bytes(5*4))
    # Include wounded members, a prisoner of the same type, a mounted mercenary,
    # a mounted companion, a regular at the wage floor and an unpaid claimant.
    stacks = [(0, 1, 0, 0), (1, 4, 2, 0), (1, 2, 0, 1), (2, 2, 0, 0),
              (4, 1, 0, 0), (3, 3, 0, 0), (6, 1, 0, 0)]
    party = (pack('<5i', 1, 1, 1, 0, 0) + string('p_main_party') + string('René')
             + bytes(68) + pack('<i', len(stacks)) + b''.join(pack('<4i', *s) for s in stacks)
             + bytes(5) + string('') + pack('<f', 0.625) + bytes(73 + 8) + notes + bytes(4))
    troops = [(16, 7), (0, 7), (1024, 8), (0, 2), (1040, 7), (16, 12), (16, 20)]
    full = (before_parties + party + bytes(4*136) + pack('<3i', 0, 0, len(troops))
            + b''.join(troop(*t) for t in troops) + bytes(42*4 + 4 + 32))
    args = ('--native', module)
    parsed = json.loads(check(full, 0, *args))
    native = parsed['native']
    assert parsed['bytesParsed'] == len(full)
    assert native['campaignDate'] == '1257-04-01'
    assert native['campaignTime'] == '17:45'
    assert (native['health'], native['maxHealth'], native['healthPercent']) == (27.5, 50, 55)
    assert native['partyLimit'] == 58 and native['morale'] == 0.625
    assert native['gold'] == 3456 and native['levelMatchesHeader']
    assert native['partyNameMatchesPlayer'] and native['memberCount'] == 12
    assert native['prisonerCount'] == 2 and native['stacks'][1]['rawWounded'] == 2
    assert [s['weeklyWagePerTroop'] for s in native['stacks']] == [0, 3, 0, 7, 6, 1, 0]
    assert [s['weeklyWages'] for s in native['stacks']] == [0, 12, 0, 14, 6, 3, 0]
    assert native['weeklyWages'] == 35
    assert native['experience'] == 900
    states = native['questStates']
    assert [(q['id'], q['progression'], q['state']) for q in states] == quests
    assert [q['questId'] for q in states] == list(range(len(quests)))
    assert [q['id'] for q in native['activeQuests']] == ['qst_open', 'qst_pending']
    assert states[0]['progressValue'] == 5 and states[0]['objective'] == 'Visit the café'
    assert [note['index'] for note in states[0]['notes']] == [0, 2, 7]
    assert all('objective' not in q for q in states[1:])
    assert states[2]['succeeded'] and states[2]['finished'] and states[2]['concluded']
    assert states[3]['failed'] and not states[3]['succeeded']
    assert states[5]['failed'] and states[5]['succeeded']
    assert states[6]['succeeded'] and not states[6]['finished']
    for bad in (full[:-1], full + b'x', before_parties + pack('<i', -1)):
        assert not check(bad, 1, *args)
print('11 synthetic cases passed')
