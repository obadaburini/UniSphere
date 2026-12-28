(() => {
    "use strict";
    const normalizeCode = value => {
        const code = value.normalize().replace(/[ـ\p{M}]/gu, "").trim().toUpperCase();
        return ({ A:"أ", B:"ب", D:"د", H:"ه", L:"ل", S:"ص", Q:"ق", "ا":"أ", "إ":"أ", "آ":"أ" })[code] || code;
    };
    function parse(value) {
        if (value.length > 64) return null;
        const text = value.normalize().replace(/ـ/g, "").trim()
            .replace(/[٠-٩]/g, d => String(d.charCodeAt(0) - 1632)).replace(/[۰-۹]/g, d => String(d.charCodeAt(0) - 1776));
        if (!text) return { sectionCode:null, roomNumber:null };
        if (/^\d{1,3}$/.test(text)) return Number(text) <= 499 ? { sectionCode:null, roomNumber:Number(text) } : null;
        const prefix = text.match(/^([\p{L}\p{M}]{1,30})(?:\s*-?\s*(\d{1,3}))?$/u);
        const suffix = text.match(/^(\d{1,3})\s*-?\s*([\p{L}\p{M}]{1,30})$/u);
        if (!prefix && !suffix) return null;
        const number = prefix ? prefix[2] : suffix[1];
        if (number !== undefined && Number(number) > 499) return null;
        return { sectionCode:normalizeCode(prefix ? prefix[1] : suffix[2]), roomNumber:number === undefined ? null : Number(number) };
    }
    window.CampusRoomInput = { parse, normalizeCode,
        invalidMessage:"Enter a section code, a room number from 0 to 499, or both (e.g. أ205).",
        wrongBuildingMessage:"This section code does not belong to the selected building.",
        missingSectionMessage:"Include the section code with the room number for this building (e.g. أ205)." };
})();
