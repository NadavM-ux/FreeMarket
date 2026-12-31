// One live 3D product on a <canvas>, drawn by the graphics card with plain WebGL 2 (no library).
// It starts exactly on top of the product picture. If anything is missing (no WebGL, no graphics card,
// an unknown product) start() returns false and the picture simply stays.
import { COMMON, LIVE, SHOW, VERTEX } from './shader.js';
import { SCENES, FRAMES, SPACE } from './models.js';
import { FAM } from './shapes.js';

const SMOOTH_PASSES = 12, MAX_PIXELS = 1.5e6, TILE = 256;
const BUDGET = 11;             // milliseconds of the graphics card per frame, for all live products together
const SLOWEST = 24;            // milliseconds for a rough drawing (a tenth of the pixels). Slower than that: no live view
const running = new Set();     // the products that are moving right now
const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
const mix = (a, b, t) => a + (b - a) * t;
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const pause = ms => new Promise(r => setTimeout(r, ms));

/** The product in a picture address: /images/products/cut/iphone-15.webp -> iphone-15 (or null when there is no 3D model). */
export function modelOf(url) {
    const name = (/\/cut\/([\w-]+)\.webp/.exec(url || '') || [])[1];
    return name && SCENES[name] && SPACE[name] ? name : null;
}

export class ProductView {
    /** box: the element the canvas fills.  img: the picture inside it. */
    constructor(box, img, name) {
        this.box = box; this.img = img; this.name = name; this.scene = SCENES[name];
        this.hasLid = this.scene.fam === 'laptop';
        this.openLid = this.hasLid ? this.scene.p.open || 1.88 : 0;
        // where the product should be, where it is, and how fast it moves (each value follows its goal like a soft spring)
        this.goal = { yaw: 0, pitch: 0, zoom: 1, lid: this.openLid, glow: 1 };
        this.now = { ...this.goal };
        this.speed = { yaw: 0, pitch: 0, zoom: 0, lid: 0, glow: 0 };
        this.softness = { yaw: 9, pitch: 9, zoom: 10, lid: 4.2, glow: 5 };
        this.scale = .5; this.passes = 0; this.tile = 0; this.lag = 16; this.visible = true;
    }

    // ---------- start and stop ----------
    async start() {
        const canvas = this.canvas = document.createElement('canvas');
        canvas.className = 'nm-3d';
        const gl = this.gl = canvas.getContext('webgl2', { alpha: true, antialias: false, depth: false, stencil: false, powerPreference: 'high-performance', failIfMajorPerformanceCaveat: true });
        if (!gl || !gl.getExtension('EXT_color_buffer_float')) return false;
        canvas.addEventListener('webglcontextlost', () => this.stop());
        try {
            const product = this.scene.glsl || FAM[this.scene.fam](this.scene.p);
            gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
            gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
            gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
            await document.fonts?.ready;
            const t = this.scene.tex ? await this.scene.tex() : {};
            this.textures = [this.picture(t.a), this.picture(t.b), this.picture(t.c), this.numbers(t.keys)];
            [this.live, this.show] = await Promise.all([this.program(COMMON + LIVE + product), this.program(SHOW)]);
            if (this.dead) return false;
            this.box.appendChild(canvas);
            this.resizer = new ResizeObserver(() => { this.measure(); this.wake(); });
            this.resizer.observe(this.box);
            this.measure();
            if (!this.testSpeed()) { this.stop(); return false; }        // too slow to turn smoothly: the picture is better
            this.drawLive(); this.drawShow();
            if (gl.getError()) throw new Error('WebGL error');
        } catch (err) {
            if (!this.dead) console.warn('3D view:', err.message);
            this.stop();
            return false;
        }
        requestAnimationFrame(() => { canvas.classList.add('on'); setTimeout(() => { if (!this.dead) this.img.classList.add('nm-3d-hidden'); }, 420); });
        this.wake();
        return true;
    }

    stop() {
        if (this.dead) return;
        this.dead = true;
        cancelAnimationFrame(this.frame); running.delete(this);
        this.resizer?.disconnect();
        this.img.classList.remove('nm-3d-hidden');
        this.canvas.remove();
        this.gl?.getExtension('WEBGL_lose_context')?.loseContext();      // gives the memory back at once
        this.onstop?.();
    }

    /** Off the screen: do nothing at all. */
    setVisible(v) { this.visible = v; if (v) this.wake(); else running.delete(this); }

    // ---------- movement ----------
    /** Changes one or more goals: { yaw, pitch, zoom, lid, glow }. jump = go there at once. */
    move(goal, jump = false) {
        Object.assign(this.goal, goal);
        const tilt = this.scene.cam[1];
        this.goal.pitch = clamp(this.goal.pitch, .02 - tilt, 1.25 - tilt);
        this.goal.zoom = clamp(this.goal.zoom, 1, 2.2);
        if (jump) { for (const k in goal) { this.now[k] = this.goal[k]; this.speed[k] = 0; } this.still = false; this.passes = this.tile = 0; }
        this.wake();
    }

    step(dt) {
        let moving = false;
        for (const k in this.now) {
            const w = this.softness[k], away = this.goal[k] - this.now[k];
            this.speed[k] += (w * w * away - 2 * w * this.speed[k]) * dt;      // a critically damped spring: no bouncing
            this.now[k] += this.speed[k] * dt;
            if (Math.abs(away) < .0006 && Math.abs(this.speed[k]) < .004) { this.now[k] = this.goal[k]; this.speed[k] = 0; } else moving = true;
        }
        return moving;
    }

    wake() { if (!this.frame && !this.dead && this.visible && this.live) { this.last = performance.now(); this.frame = requestAnimationFrame(t => this.tick(t)); } }

    tick(t) {
        this.frame = 0;
        if (this.dead || !this.visible) return;
        const gap = Math.max(4, t - this.last); this.last = t;                       // the first frame after a rest can carry an older time than wake() saw
        let moving = false;
        for (let dt = clamp(gap / 1000, 0, .05); dt > 0; dt -= .008) moving = this.step(Math.min(dt, .008)) || moving;
        let more = true;
        if (moving || !this.still) {
            running.add(this);
            this.lag += (Math.min(gap, 120) - this.lag) * .12;
            if (this.lag > 30) { this.cost *= 1.35; this.lag = 16; }                 // the page cannot keep up: count on a slower card
            else if (this.lag < 19 && this.cost > this.tested) this.cost *= .97;     // and back again when it can
            this.scale = clamp(Math.sqrt(this.share() / (this.cost * this.w * this.h)), .2, 1);
            this.passes = this.tile = 0;
            this.drawLive(); this.drawShow(); this.still = !moving;
        } else { running.delete(this); this.lag = 16; more = this.refine(); }
        if (more) this.frame = requestAnimationFrame(n => this.tick(n));
    }

    /** How long does this graphics card need for one pixel of this product? A fast card draws every pixel, a slow one draws fewer while it moves. */
    testSpeed() {
        const gl = this.gl, one = new Float32Array(4), wait = () => gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.FLOAT, one);     // reading a pixel back waits for the card
        const time = work => { const t = performance.now(); work(); wait(); return performance.now() - t; };
        const best = work => Math.min(time(work), time(work)), draw = () => this.drawLive();
        this.scale = .08; draw(); wait();                                            // a tiny drawing first: enough to recognise a very slow computer
        const idle = best(() => { });                                               // the waiting itself also takes time
        if ((best(draw) - idle) / (this.lw * this.lh) * this.w * this.h * .1 > 3 * SLOWEST) return false;
        this.scale = .3; draw(); wait();
        const ms = Math.max(best(draw) - idle, .05);
        this.cost = this.tested = ms / (this.lw * this.lh);
        const info = gl.getExtension('WEBGL_debug_renderer_info'), card = info ? gl.getParameter(info.UNMASKED_RENDERER_WEBGL) : '';
        this.slow = /swiftshader|basic render|llvmpipe/i.test(card) || this.cost * this.w * this.h > 6 * BUDGET;      // no real graphics card: one live product at a time is enough
        return this.cost * this.w * this.h * .1 < SLOWEST;
    }
    share() { return BUDGET / Math.max(1, running.size); }

    /** Standing still: draws the same view again and again, each time shifted by less than a pixel. The average has smooth edges. */
    refine() {
        if (this.passes >= SMOOTH_PASSES) return false;
        const gl = this.gl, { w, h, passes: k, live: p } = this, nx = Math.ceil(w / TILE), tiles = nx * Math.ceil(h / TILE);
        const batch = clamp(Math.floor(this.share() / (this.cost * TILE * TILE)), 1, tiles);      // small pieces, so the page stays quick
        this.use(p, w, h, this.sum[1]);
        gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.sum[0].tex);
        gl.uniform3f(p.u('uKeep'), (k * .618 + .5) % 1 - .5, (k * .382 + .25) % 1 - .5, k > 0 ? 1 : 0);
        gl.enable(gl.SCISSOR_TEST);
        for (let i = 0; i < batch && this.tile < tiles; i++, this.tile++) {
            gl.scissor(this.tile % nx * TILE, Math.floor(this.tile / nx) * TILE, TILE, TILE);
            gl.drawArrays(gl.TRIANGLES, 0, 3);
        }
        gl.disable(gl.SCISSOR_TEST);
        if (this.tile >= tiles) { this.tile = 0; this.passes++; this.sum.reverse(); this.drawShow(smooth(0, SMOOTH_PASSES * .6, this.passes)); }
        return true;
    }

    // ---------- where everything is on the screen ----------
    measure() {
        const b = this.box.getBoundingClientRect(), i = this.img, r = i.getBoundingClientRect(), css = getComputedStyle(i), px = n => parseFloat(css[n]) || 0;
        const W = this.box.clientWidth, H = this.box.clientHeight; if (!W || !H) return;
        const grow = r.width / (i.offsetWidth || 1) || 1;                           // an animation may be scaling the box right now
        const left = (r.left - b.left) / grow + px('paddingLeft'), top = (r.top - b.top) / grow + px('paddingTop');
        const w = i.offsetWidth - px('paddingLeft') - px('paddingRight'), h = i.offsetHeight - px('paddingTop') - px('paddingBottom');
        const f = FRAMES[this.name], shape = (f[2] - f[0]) / (f[3] - f[1]), pw = Math.min(w, h * shape), ph = pw / shape;
        this.pic = { x: left + (w - pw) / 2, y: top + (h - ph) / 2, w: pw, h: ph };
        this.W = W; this.H = H;
        const dense = Math.min(window.devicePixelRatio || 1, 2, Math.sqrt(MAX_PIXELS / (W * H)));
        const cw = Math.max(2, Math.round(W * dense)), ch = Math.max(2, Math.round(H * dense));
        if (cw === this.w && ch === this.h) return;
        this.canvas.width = this.w = cw; this.canvas.height = this.h = ch;
        const gl = this.gl;
        [this.fast, ...(this.sum || [])].forEach(t => { if (t) { gl.deleteTexture(t.tex); gl.deleteFramebuffer(t.fb); } });
        this.fast = this.target(cw, ch, gl.RGBA16F, gl.HALF_FLOAT, gl.LINEAR);
        this.sum = [0, 1].map(() => this.target(cw, ch, gl.RGBA16F, gl.HALF_FLOAT, gl.NEAREST));
        this.still = false; this.passes = this.tile = 0;
    }

    camera() {
        const { cam: [yaw, tilt, far], tgt: g, fov } = this.scene, [px, pz, R, lo, hi] = SPACE[this.name], n = this.now;
        const c = [px, (lo + hi) / 2, pz], cy = Math.cos(n.yaw), sy = Math.sin(n.yaw), cp = Math.cos(n.pitch), sp = Math.sin(n.pitch), rx = Math.cos(yaw), rz = -Math.sin(yaw);
        // turns a point around the product: first up / down around the camera's own horizontal line, then left / right
        const turn = v => {
            const x = v[0] - c[0], y = v[1] - c[1], z = v[2] - c[2], a = rx * x + rz * z, bx = x - a * rx, bz = z - a * rz, depth = bx * -rz + bz * rx;
            const d2 = depth * cp - y * sp, y2 = depth * sp + y * cp, qx = a * rx - rz * d2, qz = a * rz + rx * d2;
            return [c[0] + qx * cy + qz * sy, c[1] + y2, c[2] - qx * sy + qz * cy];
        };
        const eye = turn([g[0] + far * Math.sin(yaw) * Math.cos(tilt), g[1] + far * Math.sin(tilt), g[2] + far * Math.cos(yaw) * Math.cos(tilt)]), look = turn(g);
        // the middle of the product, as the camera sees it
        const sub = (a, b) => a.map((v, i) => v - b[i]), dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], unit = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
        const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
        const fw = unit(sub(look, eye)), right = unit(cross(fw, [0, 1, 0])), up = cross(right, fw), d = sub(c, eye), z = dot(d, fw), mid = [dot(d, right) / z, dot(d, up) / z];
        // As long as it has not turned, it covers the picture exactly. The further it turns, the more it is centred and made to fit.
        const f = FRAMES[this.name].map(v => v * Math.tan(fov * Math.PI / 360)), s0 = (f[2] - f[0]) / this.pic.w;
        const free = smooth(0, .7, Math.abs(n.yaw) + Math.abs(n.pitch) * 1.2), angle = tilt + n.pitch;
        const high = (hi - lo) * Math.cos(angle) + 2 * R * Math.sin(Math.max(angle, 0));
        const fit = Math.max(2 * R / (this.W * .94), high / (this.H * .84)) / z, s = mix(s0, Math.max(s0, fit), free) / n.zoom;
        const x0 = this.pic.x + (mid[0] - f[0]) / s0, y0 = this.pic.y + (f[3] - mid[1]) / s0;
        const x = mix(x0, this.W * .5, free), y = mix(y0, this.H * .47, free);
        return { eye, look, mid, s, x, y, ball: [...c, Math.hypot(R, (hi - lo) / 2) + .3] };
    }

    // ---------- drawing ----------
    use(p, w, h, target) {
        const gl = this.gl, k = this.camera(), px = this.W / w;
        gl.useProgram(p.id); gl.bindFramebuffer(gl.FRAMEBUFFER, target.fb); gl.viewport(0, 0, w, h);
        gl.uniform4f(p.u('uView'), px * k.s, px * k.s, k.mid[0] - k.x * k.s, k.mid[1] - (this.H - k.y) * k.s);
        gl.uniform4f(p.u('uBound'), ...k.ball); gl.uniform3f(p.u('uCam'), ...k.eye); gl.uniform3f(p.u('uTgt'), ...k.look);
        gl.uniform1f(p.u('uSpin'), this.now.yaw); gl.uniform1f(p.u('uGround'), this.scene.ground ?? 0); gl.uniform1f(p.u('uShadow'), this.scene.shadow ?? .55);
        gl.uniform2f(p.u('uPose'), this.now.lid, this.now.glow);
        gl.uniform1i(p.u('uPrev'), 0); gl.uniform1i(p.u('uZero'), 0);
        ['uTexA', 'uTexB', 'uTexC', 'uKeys'].forEach((n, i) => { gl.uniform1i(p.u(n), i + 1); gl.activeTexture(gl.TEXTURE1 + i); gl.bindTexture(gl.TEXTURE_2D, this.textures[i]); });
    }

    drawLive() {
        const gl = this.gl, w = this.lw = Math.max(2, Math.round(this.w * this.scale)), h = this.lh = Math.max(2, Math.round(this.h * this.scale));
        this.use(this.live, w, h, this.fast);
        gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, null);
        gl.uniform3f(this.live.u('uKeep'), 0, 0, 0);
        gl.drawArrays(gl.TRIANGLES, 0, 3);
    }

    drawShow(amount = 0) {
        const gl = this.gl, p = this.show;
        gl.useProgram(p.id); gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, this.w, this.h);
        gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.fast.tex);
        gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, this.sum[0].tex);
        gl.uniform1i(p.u('uLive'), 0); gl.uniform1i(p.u('uSmooth'), 1);
        gl.uniform2f(p.u('uPart'), this.lw / this.w, this.lh / this.h);
        gl.uniform1f(p.u('uCount'), this.passes); gl.uniform1f(p.u('uMix'), amount); gl.uniform1f(p.u('uExp'), this.scene.exp || .9);
        gl.drawArrays(gl.TRIANGLES, 0, 3);
    }

    // ---------- WebGL objects ----------
    async program(code) {
        const gl = this.gl, id = gl.createProgram(), later = gl.getExtension('KHR_parallel_shader_compile');
        const parts = [[gl.VERTEX_SHADER, VERTEX], [gl.FRAGMENT_SHADER, code]].map(([type, text]) => { const s = gl.createShader(type); gl.shaderSource(s, text); gl.compileShader(s); gl.attachShader(id, s); return s; });
        gl.bindAttribLocation(id, 0, 'a'); gl.linkProgram(id);
        while (later && !this.dead && !gl.isContextLost() && !gl.getProgramParameter(id, later.COMPLETION_STATUS_KHR)) await pause(25);   // compiles in the background: the page never freezes
        if (this.dead) throw new Error('stopped');
        if (!gl.getProgramParameter(id, gl.LINK_STATUS)) throw new Error((gl.getShaderInfoLog(parts[1]) || gl.getProgramInfoLog(id) || 'shader').slice(0, 600));
        const at = {};
        return { id, u: n => n in at ? at[n] : at[n] = gl.getUniformLocation(id, n) };
    }

    setup(tex, filter) {
        const gl = this.gl;
        for (const [k, v] of [['MIN_FILTER', filter], ['MAG_FILTER', filter], ['WRAP_S', gl.CLAMP_TO_EDGE], ['WRAP_T', gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, gl['TEXTURE_' + k], v);
        return tex;
    }
    picture(canvas) {
        const gl = this.gl, t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t);
        if (canvas) { gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, canvas); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false); }
        else gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(4));
        return this.setup(t, gl.LINEAR);
    }
    numbers(data) {
        const gl = this.gl, t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32F, data ? 1024 : 1, data ? 256 : 1, 0, gl.RGBA, gl.FLOAT, data || new Float32Array(4));
        return this.setup(t, gl.NEAREST);
    }
    target(w, h, format, type, filter) {
        const gl = this.gl, tex = gl.createTexture(), fb = gl.createFramebuffer(); gl.bindTexture(gl.TEXTURE_2D, tex);
        gl.texImage2D(gl.TEXTURE_2D, 0, format, w, h, 0, gl.RGBA, type, null); this.setup(tex, filter);
        gl.bindFramebuffer(gl.FRAMEBUFFER, fb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, tex, 0);
        return { tex, fb };
    }
}
