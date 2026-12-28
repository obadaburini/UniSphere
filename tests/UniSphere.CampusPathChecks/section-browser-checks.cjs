module.exports = async ({evaluate, check, delay}) => {
    const input = async value => { await evaluate(`document.getElementById('navigator-room').value=${JSON.stringify(value)};document.getElementById('navigator-room').dispatchEvent(new Event('input'));`); await delay(180); };
    for (const [text, section, number] of [[' أ٢٠٥ ','أ',205],['أَ٢٠٥','أ',205],['Hـ-۳۱۵','ه',315],['٢٠٥ ب','ب',205],['هـ','ه',null]])
        check(await evaluate(`JSON.stringify(CampusRoomInput.parse(${JSON.stringify(text)}))===JSON.stringify({sectionCode:${JSON.stringify(section)},roomNumber:${JSON.stringify(number)}})`), 'Browser room parser ' + text);
    for (const text of ['أ/ب205','أ ب205','أ--1','أ500','-1','1e2'])
        check(await evaluate(`CampusRoomInput.parse(${JSON.stringify(text)})===null`), 'Browser rejects ambiguous room ' + text);
    await input('أ105');
    check(await evaluate(`new URL(routeCalls.at(-1)).searchParams.get('roomNumber')==='أ105'`), 'First section is sent in route request');
    await evaluate('window.beforeSectionChange=routeCalls.length'); await input('ب٢٠٥');
    check(await evaluate(`routeCalls.length===beforeSectionChange+1 && new URL(routeCalls.at(-1)).searchParams.get('roomNumber')==='ب٢٠٥'`), 'Changing room section reroutes at identical building and location');
    await evaluate(`window.beforeWrongCode=routeCalls.length`); await input('د205');
    check(await evaluate(`routeCalls.length===beforeWrongCode && !document.querySelector('.campus-route-line') && !document.getElementById('navigator-room').checkValidity()`), 'Wrong building code clears stale route without an API request');
    await input('205');
    check(await evaluate(`!document.getElementById('navigator-room').checkValidity() && document.getElementById('navigator-room-result').textContent.includes('section code')`), 'Numeric-only multi-wing input requires explicit section');
    await input('ب');
    await evaluate(`CampusLocation.set({latitude:32.0604,longitude:36.15}, 'manual')`); await delay(180);
    check(await evaluate(`new URL(routeCalls.at(-1)).searchParams.get('roomNumber')==='ب'`), 'Recalculation after movement keeps requested section');
    await input('');
    check(await evaluate(`!new URL(routeCalls.at(-1)).searchParams.has('roomNumber') && document.getElementById('navigator-room').checkValidity()`), 'Clearing optional room restores general-building routing');
};
