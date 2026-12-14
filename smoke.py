"""Synthetic parser and local history tests. Run after dotnet build."""
import hashlib, json, os, sqlite3, subprocess, tempfile, uuid
from contextlib import closing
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
    table('factions', ['fac_one', 'fac_two'])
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
        journal = {0: 'Yesterday', 2: 'Visit the café', 7: 'Optional note'} if key == 'qst_open' and status == 0x105 else {}
        entries = b''.join(string(journal.get(i, '')) + bytes(9) for i in range(16))
        return (pack('<4i', status, -1, 0, 0) + string(key) + string('Template {s9}')
                + string('') + entries + bytes(4))
    def slot_bytes(n, values):
        return pack('<i', n) + b''.join(pack('<q', values.get(i, 0)) for i in range(n))

    def troop(flags, level, gold=3456, xp=900, hp=27.5, strength=11, trade=4, renown=76,
              role=None, faction=0, relation=2, reputation=0, title=None, prison=-1):
        if not flags & 16:
            return bytes(4 + 68) + notes + pack('<Q5i', flags, 0, 0, 0, 0, level) + bytes(4)
        slots = pack('<i', 9) + bytes(7 * 8) + pack('<2q', renown, 12)
        if role is not None:
            slots = slot_bytes(151 if relation is not None else 22,
                               {2: role, 7: renown, 8: prison, 22: relation, 52: reputation, 150: 18})
        skills = bytearray(24)
        skills[0] = 0x30 | trade
        skills[18] = 0x52   # Ironflesh 2, next skill 5.
        stats = pack('<4i7f', strength, 8, 6, 10, 12.5, 3, 4, 5, 6, 7, 8) + skills
        hero_data = pack('<Q5iIifi', flags, 0, 2, 1, 13, level, gold, xp, hp, faction)
        renamed = b'\1' + string(title) + string('') if title else b'\0'
        return slots + stats + notes + hero_data + bytes(106 * 8 + 32) + renamed + bytes(4)

    def faction(name, leader):
        return slot_bytes(22, {11: leader, 21: 0}) + bytes(8) + string(name) + bytes(9) + notes

    # Nine elapsed days cross the March/April boundary in the Native calendar.
    def before_parties(level=7, ticks=23375000, changes=None, honour=-4, world=None, membership=0):
        world = world or [faction('First', 5), faction('Second', 6)]
        flags = changes or {}
        prefix = (header + string('Slot') + string('René') + pack('<ifQ', level, ticks / 100000, ticks)
                  + bytes(36 + 20 + 20) + string('') + bytes(41) + string(''))
        return (prefix + bytes(48 + 9*4) + pack('<i3q', 3, 12, honour, membership) + bytes(8) + pack('<i', len(quests))
                + b''.join(quest(k, flags.get(k, status)) for k, status, _ in quests)
                + pack('<3i', 0, 0, len(world)) + b''.join(world) + bytes(8))
    # Include wounded members, a prisoner of the same type, a mounted mercenary,
    # a mounted companion, a regular at the wage floor and an unpaid claimant.
    stacks = [(0, 1, 0, 0), (1, 4, 2, 0), (1, 2, 0, 1), (2, 2, 0, 0),
              (4, 1, 0, 0), (3, 3, 0, 0), (6, 1, 0, 0)]
    troops = [(16, 7), (0, 7), (1024, 8), (0, 2), (1040, 7), (16, 12), (16, 20)]
    def fixture(ticks=23375000, level=7, roster=stacks, changes=None, honour=-4, lord=None,
                promoted=False, world=None, membership=0, companion=0, places=(), **stats):
        party = (pack('<5i', 1, 1, 1, 0, 0) + string('p_main_party') + string('René')
                 + bytes(68) + pack('<i', len(roster)) + b''.join(pack('<4i', *s) for s in roster)
                 + bytes(5) + string('') + pack('<f', 0.625) + bytes(73 + 8) + notes + bytes(4))
        count = 1 + len(places)
        party = pack('<2i', count, count) + party[8:] + b''.join(places)
        details = sum(136 for s in roster if not troops[s[0]][0] & 16)
        return (before_parties(level, ticks, changes, honour, world, membership) + party + bytes(details) + pack('<3i', 0, 0, len(troops))
                + troop(16, level, **stats) + b''.join(troop(*t) for t in troops[1:4])
                + troop(*troops[4], role=2 if promoted else 5, reputation=6, faction=companion)
                + troop(*troops[5], role=2, **(lord or {}))
                + troop(*troops[6], role=9, title='Lord', reputation=2) + bytes(42*4 + 4 + 32))
    full = fixture()
    args = ('--native', module)
    partial = json.loads(check(full, 0, *args))['native']['character']
    assert not {'honour', 'rightToRule', 'skills'}.intersection(partial)
    (module / 'variables.txt').write_text('player_right_to_rule\nplayer_honor\n')
    skill_rows = ['skl_trade Trade 3 10', 'skl_leadership Leadership 3 10']
    skill_rows += [f'skl_unused_{i} Reserved 256 0' for i in range(2, 36)]
    skill_rows.append('skl_ironflesh Ironflesh 0 10')
    (module / 'skills.txt').write_text('37\n' + '\n'.join(skill_rows))
    parsed = json.loads(check(full, 0, *args))
    native = parsed['native']
    ruler, claimant = native['nobles']
    assert ruler['ruler'] and ruler['troopId'] == 5 and ruler['faction'] == 'First'
    assert ruler['controversy'] == 18 and ruler['active'] and not ruler['captive']
    assert claimant['origin'] == 'claimant' and not claimant['active'] and claimant['relation'] == -1
    assert ruler['name'] == claimant['name'] and ruler['id'] != claimant['id']
    special = fixture(roster=[*stacks, (5, 1, 0, 1)], promoted=True, lord=dict(prison=0, reputation=1), honour=-11)
    companion, captive, _ = json.loads(check(special, 0, *args))['native']['nobles']
    assert companion['origin'] == 'companion' and companion['relation'] == -1
    assert captive['captive'] and captive['party'] == 'René' and captive['relation'] == 0
    ch = native['character']
    assert [ch[k] for k in ('strength','agility','intelligence','charisma','attributePoints',
            'skillPoints','proficiencyPoints','renown','honour','rightToRule')] == [11,8,6,10,1,2,13,76,-4,12]
    assert ch['proficiencies'] == [12.5,3,4,5,6,7,8]
    assert [(s['index'], s['attribute'], s['level']) for s in ch['skills']] == [
        (0, 'Charisma', 4), (1, 'Charisma', 3), (36, 'Strength', 2)]
    assert 'progress' not in native  # inconsistent level and XP
    progress = json.loads(check(fixture(level=2, xp=980), 0, *args))['native']['progress']
    assert progress == dict(start=600, target=1360, remaining=380, fraction=0.5)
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
    start = full.index(pack('<i', len(stacks)) + b''.join(pack('<4i', *s) for s in stacks))
    invalid_id = full[:start + 20] + pack('<i', len(troops)) + full[start + 24:]
    for bad in (full[:-1], full + b'x', before_parties() + pack('<i', -1),
                invalid_id, fixture(level=-1), fixture(hp=float('nan')),
                fixture(roster=[stacks[0], (1, 1, 2, 0)]),
                full.replace(string('René'), pack('<i', 1) + b'\xff', 1),
                full.replace(header, pack('<4sii', b'WRDR', 1173, 0), 1)):
        assert not check(bad, 1, *args)
    for table_name, old, duplicate in [('troops', 'trp_helper', 'trp_player'),
                                       ('quests', 'qst_clear', 'qst_open')]:
        definitions = module / (table_name + '.txt')
        original = definitions.read_text(encoding='utf-8')
        definitions.write_text(original.replace(old, duplicate), encoding='utf-8')
        assert not check(full, 1, *args)
        definitions.write_text(original, encoding='utf-8')

    # Each invocation starts a fresh process. Only the synthetic slot gets overwritten.
    profile = 'test-' + uuid.uuid4().hex
    local = Path(os.environ['LOCALAPPDATA']) if os.name == 'nt' else Path(
        os.environ.get('XDG_DATA_HOME', Path.home() / '.local/share'))
    database = local / 'Warband Chronicle' / f'history-{profile}.db'
    assert not database.exists()
    def cli(*cmd, code=0):
        p = subprocess.run(['dotnet', 'bin/Debug/net10.0/Chronicle.dll', '--db', profile, *map(str, cmd)],
                           capture_output=True)
        assert p.returncode == code, (cmd, p.stderr)
        if code:
            assert not p.stdout
            return p.stderr
        return json.loads(p.stdout)

    def ingest(blob, *branch, group='Test', code=0):
        path.write_bytes(blob)
        result = cli('import', path, *args, '--campaign', group, *branch, code=code)
        assert path.read_bytes() == blob
        if not code:
            assert result['sha256'] == hashlib.sha256(blob).hexdigest().upper()
        return result

    try:
        # Invalid hero stacks must leave no history behind. A later valid
        # import must still work, including separate stacks of regulars.
        for roster in (stacks[1:], [stacks[0], *stacks], [(0, 2, 0, 0), *stacks[1:]],
                       [(0, 1, 0, 1), *stacks[1:]], [*stacks, (4, 1, 0, 1)]):
            assert b'main party' in ingest(fixture(roster=roster), code=1)
        assert not cli('campaigns')
        excessive = full[:start] + pack('<i', 65537) + bytes(65537 * 16) + full[start + 4:]
        assert b'main party stack' in ingest(excessive, code=1)
        with path.open('wb') as oversized:
            oversized.truncate(128 * 1024 * 1024 + 1)
        assert b'128 MiB' in cli('import', path, *args, '--campaign', 'Test', code=1)
        assert not cli('campaigns')
        first = ingest(full)
        a = first['snapshotId']
        assert first['imported'] and not ingest(full)['imported']
        original = cli('snapshots', 'Test')
        with closing(sqlite3.connect(database)) as db:
            remove_beta = ('ALTER TABLE snapshots DROP COLUMN provisions; ALTER TABLE snapshots DROP COLUMN note; '
                           'ALTER TABLE snapshots DROP COLUMN signature_key; ALTER TABLE campaigns DROP COLUMN archived; ')
            remove_places = remove_beta + ('DROP TABLE settlements; DROP TABLE rolls; '
                             'ALTER TABLE snapshots DROP COLUMN transfers; PRAGMA user_version = 4;')
            remove_realm = remove_places + ('DROP TABLE diplomacy; DROP TABLE kingdoms; DROP INDEX children; '
                            'ALTER TABLE snapshots DROP COLUMN player_faction; '
                            'ALTER TABLE snapshots DROP COLUMN realm_changes; PRAGMA user_version = 3;')
            db.executescript(remove_realm + 'ALTER TABLE snapshots DROP COLUMN nobility_ready; PRAGMA user_version = 2;')
        # A table name collision must roll the whole migration back, including ALTER TABLE.
        assert b'already exists' in cli('campaigns', code=1)
        with closing(sqlite3.connect(database)) as db:
            assert db.execute('PRAGMA user_version').fetchone() == (2,)
            assert 'nobility_ready' not in {r[1] for r in db.execute('PRAGMA table_info(snapshots)')}
            assert db.execute('SELECT COUNT(*) FROM nobles').fetchone() == (2,)
            db.executescript('DROP TABLE nobles; ALTER TABLE snapshots DROP COLUMN character_json; PRAGMA user_version = 1;')
        assert 'character' not in cli('summary', 'Test')['latest']
        assert not cli('nobility', 'Test')['recorded']
        path.write_bytes(fixture(gold=555))
        reprocess = ('reprocess', path, *args, '--campaign', 'Test')
        assert b'SHA-256' in cli(*reprocess, code=1)
        assert 'character' not in cli('summary', 'Test')['latest']
        path.write_bytes(full)
        filled = cli(*reprocess)
        assert filled['noblesUpdated'] and 'noblesUpdated' not in cli(*reprocess)
        assert filled['characterUpdated'] and not filled['imported'] and filled['snapshotId'] == a
        assert cli('summary', 'Test')['latest']['character'] == ch
        assert cli('snapshots', 'Test') == original and 'characterUpdated' not in ingest(full)
        assert b'parent' in ingest(full, '--after', a, group='Invalid', code=1).lower()
        assert len(cli('campaigns')) == 1  # Creating the invalid campaign rolled back.
        later = fixture(23575000, 8, [stacks[0], (1, 3, 1, 0), (1, 2, 0, 0), *stacks[4:]],
                        {'qst_open': 0x1600, 'qst_pending': 0xa00, 'qst_clear': 0x100,
                         'qst_neutral': 0xe00}, gold=3556, xp=1200, hp=39,
                         strength=12, trade=5, renown=78, honour=-6, promoted=True,
                         lord=dict(relation=7, faction=1, title='Lord ' + 'Long Name ' * 20))
        assert b'--after' in ingest(later, code=1)
        b = ingest(later, '--after', a)['snapshotId']
        assert ingest(later, '--root')['snapshotId'] == b
        summary = cli('summary', 'Test')
        ledger = summary['treasury']
        assert ledger['estimatedWeeks'] == 3556 / 24
        assert [r.get('goldChange') for r in ledger['rows']] == [None, 100]
        assert [r.get('wageChange') for r in ledger['rows']] == [None, -11]
        info = summary['latest']['info']
        assert (info['player'], info['level'], info['morale'], info['partyLimit']) == ('René', 8, 0.625, 58)
        assert info['parentId'] == a and info['importedUtc'].endswith('Z')
        history = cli('history', 'Test')
        assert history['initial']['questStates'][0]['objective'] == 'Visit the café'
        delta = cli('compare', a, b)
        assert history['changes'] == [delta] and delta['time']['deltaTicks'] == 200000
        observed = delta['observed']
        assert {c.get('skillId', c['name']): c['value']['delta'] for c in observed['character']} == {
            'Level': 1, 'Experience': 300, 'Strength': 1, 'skl_trade': 1, 'Renown': 2, 'Honour': -2}
        assert [observed[k]['delta'] for k in ('gold', 'experience', 'level', 'health',
                'memberCount', 'prisonerCount')] == [100, 300, 1, 11.5, -1, -2]
        assert delta['calculated']['weeklyWages']['delta'] == -11
        assert {(s['troopId'], s['isPrisoner'], s['count']['delta'], s['wounded']['delta'])
                for s in observed['stacks']} == {(1, False, 1, -1), (1, True, -2, 0), (2, False, -2, 0)}
        assert {q['id']: q.get('transition') for q in observed['quests']} == {
            'qst_open': 'completedSuccessfully', 'qst_pending': 'failed',
            'qst_clear': 'activated', 'qst_neutral': None}
        reverse = cli('compare', b, a)
        assert reverse['relation'] == 'reverse' and reverse['observed']['gold']['delta'] == -100
        assert all('transition' not in q for q in reverse['observed']['quests'])

        # A fork at a paused clock and an older root must never splice into the first path.
        fork = ingest(fixture(changes={'qst_open': 0}, roster=[stacks[0]], gold=10,
                              lord=dict(relation=-10)), '--after', a)['snapshotId']
        older = fixture(ticks=23000000)
        assert b'predates' in ingest(older, '--after', a, code=1)
        root = ingest(older, '--root')['snapshotId']
        assert [s['id'] for s in cli('snapshots', 'Test')] == [root, a, fork, b]
        assert b'--tip' in cli('history', 'Test', code=1)
        assert cli('history', 'Test', '--tip', b) == history
        reset = cli('history', 'Test', '--tip', fork)['changes'][0]['observed']['quests'][0]
        assert reset['after']['state'] == 'unmarked' and 'transition' not in reset
        assert cli('compare', b, fork)['relation'] == 'separateBranches'
        end = ingest(fixture(ticks=23675000, gold=3333, lord=dict(relation=None)), '--after', b)['snapshotId']
        def register(tip, *extra):
            return cli('nobility', 'Test', '--tip', tip, *extra)
        assert len(register(a)['rows']) == 2 and 'improvement' not in register(a)
        assert register(b)['improvement']['change'] == 5 and 'decline' not in register(b)
        assert register(fork)['decline']['change'] == -12 and 'improvement' not in register(fork)
        assert register(end)['unknown'] == 1 and register(end)['neutral'] == 0
        sup = register(b, '--troop', 5)
        assert sup['row']['previous'] == 2 and sup['row']['change'] == 5 and sup['row']['factionChanged']
        assert not sup['row']['noble']['ruler'] and len(sup['row']['noble']['name']) > 150
        assert register(b, '--troop', 6)['row']['change'] == 0
        promoted = register(b, '--troop', 4)
        assert promoted['history']['firstAppearance'] == b and 'change' not in promoted['row']
        history_end = register(end, '--troop', 5)['history']
        assert (history_end['highest'], history_end['lowest'], history_end['lastAppearance']) == (7, 2, end)
        assert [r.get('relation') for r in history_end['observations']] == [2, 7, None]
        assert [r['snapshotId'] for r in register(fork, '--troop', 5)['history']['observations']] == [a, fork]
        assert register(a, '--troop', 5)['history']['highest'] == 2
        again = ingest(fixture(ticks=23775000, promoted=True), '--after', end)['snapshotId']
        assert 'change' not in register(again, '--troop', 4)['row']
        assert 'change' not in register(again, '--troop', 5)['row']
        def accounts(tip):
            return cli('summary', 'Test', '--tip', tip)['treasury']
        assert accounts(b) == ledger
        assert accounts(a)['netChange'] == 0 and accounts(a)['highest'] == accounts(a)['lowest'] == 3456
        branch = accounts(fork)
        assert 'estimatedWeeks' not in branch and branch['lowest'] == 10 and branch['highest'] == 3456
        assert branch['netChange'] == -3446 and branch['rows'][-1]['wageChange'] == -35
        running = accounts(end)
        assert [r['snapshotId'] for r in running['rows']] == [a, b, end]
        assert [running[k] for k in ('highest','lowest','positiveChanges','negativeChanges','netChange')] == [
            3556, 3333, 100, -223, -123]
        with closing(sqlite3.connect(database)) as db:
            db.execute('UPDATE snapshots SET character_json = NULL WHERE id = ?', (a,))
            db.commit()
        assert [c['name'] for c in cli('compare', a, b)['observed']['character']] == ['Level', 'Experience']
        assert ingest(full)['characterUpdated']
        other = ingest(full, group='Other')['snapshotId']
        assert other != a and b'same campaign' in cli('compare', a, other, code=1)
        variables = module / 'variables.txt'
        definitions = variables.read_bytes()
        variables.unlink()
        ingest(special, group='Partial')
        assert cli('nobility', 'Partial')['unknown'] == 2
        variables.write_bytes(definitions)
        restored = cli('reprocess', path, *args, '--campaign', 'Partial')
        assert restored['characterUpdated'] and restored['noblesUpdated'] and not restored['imported']
        assert cli('nobility', 'Partial')['unknown'] == 0
        # A tiny compiled faction range including a dormant player faction and a non-kingdom.
        variables.write_bytes(definitions + b'players_kingdom\n')
        codes = ['fac_no_faction', '0 fac_player_supporters_faction', 'fac_kingdom_1',
                 'fac_kingdom_2', 'fac_kingdoms_end']
        table('factions', codes)

        def political(ab=0, ba=0, truce=0, days=0, name='First', state=0, player=False,
                      leader=5, marshal=-1, lord=2, short=False, membership=0, places=()):
            def row(label, values, target=0, raw=0):
                relations = [0.0] * len(codes)
                relations[target] = raw
                return (slot_bytes(22 if short else 140, values) + pack('<5f', *relations)
                        + string(label) + pack('<BIi', label == name != 'First', 0xffaa1100, 0) + notes)
            world = [row('None', {}), row('Crown', {21: 0 if player else 2, 11: 0, 8: -1}),
                     row(name, {11: leader, 8: marshal, 122: truce, 132: 4}, 3, ab),
                     row('Second', {11: 999, 8: -1, 21: state}, 2, ba), row('End', {})]
            return fixture(ticks=23375000 + 2400000 * days, world=world, membership=1 if player else membership,
                           promoted=True, companion=2, lord=dict(faction=lord), places=places)

        def record(blob, parent=None):
            branch = () if parent is None else ('--after', parent)
            return ingest(blob, *branch, group='Politics')['snapshotId']

        def read(tip):
            return cli('realm', 'Politics', '--tip', tip)

        def active_pairs(tip):
            return [p for p in read(tip)['current']['pairs'] if p['active']]

        def events(tip):
            return [c['kind'] for span in read(tip)['history'] for c in span['changes']]

        peace_blob = political()
        peace = record(peace_blob)
        war = record(political(-.5, -.25), peace)
        assert events(peace) == [] and events(war) == ['warBegan']
        stored = read(war)['current']
        assert len(stored['pairs']) == 3 and 'activePairs' not in stored
        assert all(p['a'] < p['b'] for p in stored['pairs'])
        pair, = active_pairs(war)
        assert pair['status'] == 'War' and [pair[k]['relation'] for k in ('forward','reverse')] == [-.5,-.25]
        truce = record(political(truce=2), war)
        side, = active_pairs(truce)
        assert side['status'] == 'Truce' and side['forward']['truceDays'] == 2
        assert side['forward']['provocationDays'] == 4 and side['reverse']['truceDays'] == 0
        expired = record(political(days=3), truce)
        assert events(expired) == ['warBegan','peaceEstablished','truceBegan','truceExpired']
        assert events(record(political(days=1), truce))[-1] == 'truceEnded'
        for blob in (political(-.5, 0), political(float('nan')), political(-.001, -.001), political(short=True)):
            unknown = record(blob, war)
            assert active_pairs(unknown)[0]['status'] == 'Unknown'
            assert events(unknown) == ['warBegan']
        court = record(political(name='New', leader=4, marshal=5, player=True), peace)
        current = read(court)['current']
        assert current['affiliation'] == 'Crown' and sum(k['listed'] for k in current['kingdoms']) == 3
        assert current['kingdoms'][1]['renamed'] and current['kingdoms'][1]['colour'] == 0xffaa1100
        assert set(events(court)) == {'playerKingdomAppeared','renamed','leaderChanged','marshalChanged','playerFactionChanged'}
        assert events(record(political(lord=3), peace)) == ['allegianceChanged']
        defeated = record(political(state=1), peace)
        assert not active_pairs(defeated) and events(defeated) == ['kingdomInactive']
        assert events(record(political(days=4), defeated)) == ['kingdomInactive','kingdomActive']
        missing = record(political(lord=999, membership=999, leader=999), peace)
        assert not events(missing) and 'affiliation' not in read(missing)['current']
        table('factions', [*codes[:3], 'fac_civilian', codes[4]])
        absent = record(political(-.5, -.5, days=5), peace)
        assert not events(absent) and sum(k['listed'] for k in read(absent)['current']['kingdoms']) == 1
        table('factions', codes)
        assert b'--tip' in cli('realm', 'Politics', code=1)
        assert 'politics' not in cli('compare', war, court)
        assert b'campaign' in cli('realm', 'Test', '--tip', war, code=1)
        # Roll a populated database back to the v3 layout. A DDL collision must leave it intact.
        with closing(sqlite3.connect(database)) as db:
            db.executescript(remove_realm + 'CREATE TABLE diplomacy(x);')
        assert b'already exists' in cli('campaigns', code=1)
        with closing(sqlite3.connect(database)) as db:
            assert db.execute('PRAGMA user_version').fetchone() == (3,)
            assert 'realm_changes' not in {r[1] for r in db.execute('PRAGMA table_info(snapshots)')}
            db.executescript('DROP TABLE diplomacy;')
        assert 'current' not in read(war)
        restore = ('reprocess', path, *args, '--campaign', 'Politics')
        path.write_bytes(political(-.5, -.25))
        assert cli(*restore)['realmUpdated'] and events(war) == []
        path.write_bytes(political(days=100))
        assert b'SHA-256' in cli(*restore, code=1) and 'current' not in read(peace)
        path.write_bytes(peace_blob)
        assert cli(*restore)['realmUpdated'] and events(war) == ['warBegan']
        assert 'realmUpdated' not in cli(*restore) and events(war) == ['warBegan']
        # Settlement history is independent of political membership and never
        # crosses a missing observation or a sibling branch.
        def center(index, key, label, kind, owner, faction=2, size=5, wealth=55, raid=0, siege=-1, bound=6, slots=138):
            props = {0: kind, 7: owner, 26: -2, 35: raid, 47: 99, 48: 14, 50: wealth,
                     54: siege, 120: bound, 131: 1, 134: 1}
            return (pack('<3i', 1, index, index) + string(key) + string(label) + bytes(16) + pack('<i', faction)
                    + bytes(48) + pack('<9i', 2, 1, size, 1, 0, 1, 2, 0, 1)
                    + bytes(5) + string('') + bytes(85) + notes + slot_bytes(slots, props))

        def domain(owner, siege=-1, **kw):
            return political(places=[
                center(6, 'p_town_1', 'Oak', 3, 5, siege=siege),
                center(7, 'p_castle_1', 'Ash', 2, -1, slots=3),
                center(8, 'p_village_1', 'Elm', 4, owner, **kw),
                center(9, 'p_town_training', 'Fields', 3, 0),
                center(10, 'p_town_8', 'Camp', 1, 0)])

        def keep(blob, parent=None, code=0):
            return ingest(blob, *(('--after', parent) if parent else ()), group='Places', code=code)

        def directory(key, *opts):
            return cli('settlements', 'Places', '--tip', key, *opts)

        start = domain(-1)
        gained = domain(0, faction=3, size=8, raid=1, bound=7, wealth=85, siege=0)
        lost = domain(5, raid=2)
        root = keep(start)['snapshotId']
        mine = keep(gained, root)['snapshotId']
        other = keep(domain(5), root)['snapshotId']
        gone = keep(lost, mine)['snapshotId']
        healed = keep(domain(5, wealth=62), gone)['snapshotId']
        absent = keep(political(), healed)['snapshotId']
        unknown = keep(domain(999), absent)['snapshotId']
        data = directory(root)
        assert len(data['settlements']) == 3 and not data['transfers']
        ash, oak, elm = data['settlements']
        assert ash['ownership'] == 'Unknown' and not {'status','lord','relation','prosperity','buildings'}.intersection(ash)
        assert oak['ownership'] == 'Noble' and oak['tariffs'] == 14 and oak['status'] == 'No siege'
        assert elm['ownership'] == 'Unassigned' and elm['improvements'] == ['Mill', 'Messenger post']
        assert (elm['boundName'], elm['relation'], elm['rents'], elm['prisoners']) == ('Oak', -2, 99, 2)
        visits = directory(healed, '--place', 'p_village_1')
        assert [r['id'] for r in visits] == [root, mine, gone, healed]
        places = [r['place'] for r in visits]
        assert [p['status'] for p in places] == ['Normal','Being raided','Looted','Normal']
        assert [p['ownership'] for p in places] == ['Unassigned','Player','Noble','Noble']
        assert (places[1]['wealth'], places[1]['boundName'], places[1]['garrison']) == ('Very rich','Ash',8)
        assert places[-1]['roster'][0]['wounded'] == 1 and places[-1]['roster'][1]['prisoner']
        assert directory(mine)['settlements'][1]['status'] == 'Under siege'
        assert directory(mine)['transfers'][0]['kingdom'] == 'Second'
        assert directory(other)['transfers'][0]['to'] == 'trp_kingdom_1_lord'
        assert not directory(absent)['recorded'] and not directory(unknown)['transfers']
        assert 'place' not in directory(unknown, '--place', 'p_village_1')[-2]
        assert directory(unknown)['settlements'][-1]['ownership'] == 'Unknown'
        assert b'Duplicate main party' in keep(political(places=[
            center(1, 'p_main_party', 'Other', 3, 5)]), root, code=1)
        for identifiers in ([(1, 'p_town_1'), (2, 'p_town_1')], [(1, 'p_town_1'), (1, 'p_town_2')]):
            assert b'Duplicate settlement' in keep(political(places=[
                center(i, key, 'Oak', 3, 5) for i, key in identifiers]), root, code=1)
        # Exercise rollback during settlement insertion even though the parser
        # now rejects duplicate identifiers before opening the transaction.
        with closing(sqlite3.connect(database)) as db:
            db.executescript('''CREATE TRIGGER duplicate_site AFTER INSERT ON settlements
                BEGIN INSERT INTO settlements SELECT * FROM settlements WHERE snapshot_id = NEW.snapshot_id; END;''')
        assert b'UNIQUE' in keep(domain(5, wealth=61), root, code=1)
        with closing(sqlite3.connect(database)) as db:
            db.executescript('DROP TRIGGER duplicate_site;')
        original = cli('snapshots', 'Places')
        assert len(original) == 7
        with closing(sqlite3.connect(database)) as db:
            assert db.execute('SELECT COUNT(*) FROM rolls').fetchone() == (2,)
            db.executescript(remove_places + 'CREATE TABLE settlements(x);')
        assert b'already exists' in cli('campaigns', code=1)
        with closing(sqlite3.connect(database)) as db:
            assert db.execute('PRAGMA user_version').fetchone() == (4,)
            assert 'transfers' not in {r[1] for r in db.execute('PRAGMA table_info(snapshots)')}
            db.executescript('DROP TABLE settlements;')
        assert not directory(root)['recorded']
        refill = ('reprocess', path, *args, '--campaign', 'Places')
        path.write_bytes(domain(-2))
        assert b'SHA-256' in cli(*refill, code=1)
        for blob in (lost, gained, domain(5)):
            path.write_bytes(blob)
            assert cli(*refill)['settlementsUpdated']
        assert directory(mine)['transfers'] == [] and directory(gone)['transfers'][0]['from'] == 'trp_player'
        path.write_bytes(start)
        assert cli(*refill)['settlementsUpdated'] and 'settlementsUpdated' not in cli(*refill)
        assert directory(mine)['transfers'][0]['to'] == 'trp_player'
        assert directory(other)['transfers'][0]['to'] == 'trp_kingdom_1_lord'
        assert cli('snapshots', 'Places') == original
        with closing(sqlite3.connect(database)) as db:
            assert db.execute('PRAGMA user_version').fetchone() == (6,)
            for table_name in ('kingdoms', 'diplomacy'):
                try:
                    db.execute(f'INSERT INTO {table_name} SELECT * FROM {table_name} LIMIT 1')
                    raise AssertionError('Duplicate accepted')
                except sqlite3.IntegrityError:
                    db.rollback()
            assert db.execute('SELECT COUNT(*) FROM nobles WHERE snapshot_id=?', (a,)).fetchone() == (2,)
            assert not db.execute('PRAGMA foreign_key_check').fetchall()
            assert db.execute('PRAGMA integrity_check').fetchone() == ('ok',)
            db.execute('PRAGMA user_version = 99')
        assert b'version' in cli('campaigns', code=1)
    finally:
        for suffix in ('', '-journal', '-wal', '-shm'):
            Path(str(database) + suffix).unlink(missing_ok=True)
print('Parser, character, treasury, nobility, diplomacy, settlements, history, branching, integrity and migration checks passed')
