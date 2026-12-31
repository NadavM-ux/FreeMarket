// FreeMarket - the ribbon of light.
// One long brush stroke on its own layer (a fixed canvas behind the page). It draws itself while you scroll and moves a little
// slower than the page, with a soft shadow under it, so it seems to float. Written in plain WebGL, no library.
// <canvas data-ribbon="page"> follows the whole page, <canvas data-ribbon="panel"> fills the box it is in (login, register).
'use strict';

(() => {
    const SLOW = .86;                       // speed compared with the page
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    const VERTEX = `
attribute vec2 a_at, a_side; attribute vec2 a_uv;
uniform vec2 u_view; uniform float u_scroll, u_wide, u_drop;
varying vec2 uv;
void main() {
    vec2 p = a_at + a_side * u_wide + vec2(0., u_drop - u_scroll);
    uv = vec2(a_uv.x, a_uv.y * u_wide);
    gl_Position = vec4(p.x / u_view.x * 2. - 1., 1. - p.y / u_view.y * 2., 0., 1.);
}`;
    const FRAGMENT = `
precision highp float;
varying vec2 uv;                            // x: how far along the ribbon in pixels, y: -1 top edge, 1 bottom edge
uniform float u_head, u_shadow, u_flow;
float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}
vec3 paint(float t) {                       // the logo's blue, pale sky, cream, apricot, night blue
    vec3 c = mix(vec3(.62, .77, .90), vec3(.10, .40, .80), smoothstep(-1., -.55, t));
    c = mix(c, vec3(.60, .77, .87), smoothstep(-.45, -.12, t));
    c = mix(c, vec3(.98, .92, .74), smoothstep(-.10, .14, t));
    c = mix(c, vec3(.95, .68, .38), smoothstep(.18, .46, t));
    return mix(c, vec3(.11, .22, .42), smoothstep(.56, .92, t));
}
void main() {
    float s = uv.x + u_flow, v = uv.y;
    float wide = noise(vec2(s * .0016, v * 2.6)) - .5, hair = noise(vec2(s * .0030, v * 21.)) - .5, fine = noise(vec2(s * .006, v * 64.)) - .5;
    float front = smoothstep(0., 90., u_head - uv.x - 170. * noise(vec2(3., v * 17.)));      // the wet end of the brush is uneven
    if (u_shadow > 0.) {
        float a = 1. - smoothstep(.15, 1., abs(v)); gl_FragColor = vec4(vec3(.06, .08, .12) * a * a * u_shadow * front, a * a * u_shadow * front); return;
    }
    vec3 c = paint(v * .95 + wide * .75 + hair * .34);
    c += fine * .10 + (noise(vec2(s * .0042, 7.)) - .5) * .16;                                 // hairs of the brush, light along the ribbon
    float a = 1. - smoothstep(.70, .98, abs(v) + hair * .30 + fine * .16);
    a *= front * (.93 + fine * .3);
    a = clamp(a, 0., 1.); gl_FragColor = vec4(c * a, a);
}`;

    /** A smooth line through the points [x, y, half width] -> triangles for the graphics card. */
    function strip(points) {
        const at = [], side = [], uv = [], mid = [];
        let length = 0, last = null;
        const q = i => points[Math.min(points.length - 1, Math.max(0, i))];
        for (let i = 0; i < points.length - 1; i++) for (let k = 0; k < 48; k++) {
            const t = k / 48, [a, b, c, d] = [q(i - 1), q(i), q(i + 1), q(i + 2)];
            const at3 = n => .5 * (2 * b[n] + (c[n] - a[n]) * t + (2 * a[n] - 5 * b[n] + 4 * c[n] - d[n]) * t * t + (3 * b[n] - a[n] - 3 * c[n] + d[n]) * t * t * t);
            mid.push([at3(0), at3(1), Math.max(6, at3(2))]);
        }
        mid.forEach((m, i) => {
            const a = mid[Math.max(0, i - 1)], b = mid[Math.min(mid.length - 1, i + 1)], dx = b[0] - a[0], dy = b[1] - a[1], l = Math.hypot(dx, dy) || 1;
            if (last) length += Math.hypot(m[0] - last[0], m[1] - last[1]);
            last = m; m.length3 = length;
            for (const e of [-1, 1]) { at.push(m[0], m[1]); side.push(-dy / l * m[2] * e, dx / l * m[2] * e); uv.push(length, e); }
        });
        return { at, side, uv, mid, length, count: mid.length * 2 };
    }

    /** The way of the ribbon down a page: through the banner, off to the right, then from side to side to the footer. */
    function pagePath(w, height, view) {
        const banner = document.querySelector('.nm-banner'), small = w < 768, k = small ? .62 : 1, p = [];
        let y;
        if (banner) {
            const r = banner.getBoundingClientRect(), top = r.top + scrollY, h = r.height, wide = Math.min(92, h * .16);
            p.push([-.22 * w, top + h * .74, wide * .7], [.02 * w, top + h * .86, wide], [.28 * w, top + h * .93, wide * 1.05], [.56 * w, top + h * .87, wide * 1.12], [.82 * w, top + h * .70, wide], [1.08 * w, top + h * .46, wide * .9]);
            y = top + h;
            // the iPhone card has a ribbon of its own: this one waits outside and comes back from the right, next to the product list
            const scene = document.querySelector('.nm-scene');
            if (scene) { const low = scene.getBoundingClientRect().bottom + scrollY; y = low - (1 - SLOW) * (low - view * .5) + 40; p.push([1.3 * w, top + h * .9, wide], [1.3 * w, y - 200, 70 * k]); }
        } else {
            // on a product page or a list: along the right edge first, so it stays clear of the text
            y = view * 1.02; const x = (small ? 1.16 : 1.03) * w; p.push([x, -200, 60 * k], [x - 20, view * .3, 70 * k], [x + 20, view * .7, 74 * k]);
        }
        const end = (height - view) * SLOW + view + 300, step = small ? 620 : 760;
        for (let right = true; y < end; y += step, right = !right) {
            const near = right ? 1 : 0, far = 1 - near, x = f => (near + (far - near) * f) * w;
            p.push([x(-.16), y + step * .10, 78 * k], [x(-.04), y + step * .36, 74 * k], [x(.26), y + step * .60, 90 * k], [x(.62), y + step * .74, 84 * k], [x(.98), y + step * .92, 76 * k]);
        }
        return p;
    }
    /** In a box: one wide S from the lower left to the upper right. */
    const panelPath = (w, h) => {
        const k = Math.min(120, h * .15);
        return [[-.25 * w, h * .52, k * .8], [.05 * w, h * .72, k], [.38 * w, h * .80, k * 1.1], [.66 * w, h * .60, k * 1.05], [.82 * w, h * .36, k * .9], [1.06 * w, h * .20, k * .9], [1.3 * w, h * .16, k]];
    };

    function ribbon(canvas) {
        const kind = canvas.dataset.ribbon, page = kind === 'page', gl = canvas.getContext('webgl', { alpha: true, premultipliedAlpha: true, antialias: true });
        if (!gl) return false;
        const program = gl.createProgram();
        for (const [type, code] of [[gl.VERTEX_SHADER, VERTEX], [gl.FRAGMENT_SHADER, FRAGMENT]]) {
            const s = gl.createShader(type); gl.shaderSource(s, code); gl.compileShader(s); gl.attachShader(program, s);
        }
        gl.linkProgram(program);
        if (!gl.getProgramParameter(program, gl.LINK_STATUS)) return false;
        gl.useProgram(program); gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
        const u = n => gl.getUniformLocation(program, n), at = ['a_at', 'a_side', 'a_uv'].map(n => [gl.getAttribLocation(program, n), gl.createBuffer()]);
        const U = { view: u('u_view'), scroll: u('u_scroll'), wide: u('u_wide'), drop: u('u_drop'), head: u('u_head'), shadow: u('u_shadow'), flow: u('u_flow') };
        let line, w, h, head = calm ? 1e9 : 0, frame = 0, before = 0;

        function measure() {
            const box = page ? { clientWidth: document.documentElement.clientWidth, clientHeight: innerHeight } : canvas.parentElement, dpr = Math.min(devicePixelRatio || 1, 1.5);
            w = box.clientWidth; h = box.clientHeight;
            if (!w || !h) return;
            canvas.width = w * dpr; canvas.height = h * dpr; gl.viewport(0, 0, canvas.width, canvas.height);
            line = strip(page ? pagePath(w, document.documentElement.scrollHeight, h) : panelPath(w, h));
            [line.at, line.side, line.uv].forEach((data, i) => {
                gl.bindBuffer(gl.ARRAY_BUFFER, at[i][1]); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(data), gl.STATIC_DRAW);
                gl.enableVertexAttribArray(at[i][0]); gl.vertexAttribPointer(at[i][0], 2, gl.FLOAT, false, 0, 0);
            });
            gl.uniform2f(U.view, w, h);
            ask();
        }
        /** How much of the ribbon should be there: everything that starts above the lower part of the window. */
        function goal() {
            if (!page) return line.length + 300;
            const low = scrollY * SLOW + h * .86;
            let far = 0;
            for (const m of line.mid) { if (m[1] > low) break; far = m.length3; }
            return far + 260;
        }
        function draw(now) {
            frame = 0;
            const to = goal(), dt = Math.min(50, now - before || 16); before = now;
            if (head < to) head = Math.min(to, head + Math.max(dt * .25, (to - head) * (1 - Math.exp(-dt / 420))));      // fast at first, then slower
            gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT);
            gl.uniform1f(U.scroll, page ? scrollY * SLOW : 0); gl.uniform1f(U.head, head); gl.uniform1f(U.flow, page ? scrollY * .35 : 0);
            const pass = (wide, drop, shadow) => { gl.uniform1f(U.wide, wide); gl.uniform1f(U.drop, drop); gl.uniform1f(U.shadow, shadow); gl.drawArrays(gl.TRIANGLE_STRIP, 0, line.count); };
            pass(1.25, 46, .26);
            pass(1, 0, 0);
            if (head < to) ask();
        }
        function ask() { if (!frame && line) frame = requestAnimationFrame(draw); }

        measure();
        let wait; new ResizeObserver(() => { clearTimeout(wait); wait = setTimeout(measure, 120); }).observe(page ? document.body : canvas.parentElement);
        if (page) { addEventListener('scroll', ask, { passive: true }); addEventListener('resize', () => { clearTimeout(wait); wait = setTimeout(measure, 120); }); }
        canvas.addEventListener('webglcontextlost', () => document.documentElement.classList.add('no-ribbon'));
        return true;
    }

    // No WebGL: the still picture (images/light.webp) is shown instead (site.css)
    for (const canvas of document.querySelectorAll('canvas[data-ribbon]')) if (!ribbon(canvas)) document.documentElement.classList.add('no-ribbon');
})();
