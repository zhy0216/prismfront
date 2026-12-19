// Position relative to the centre of the overlay (1774 × 887 paintings),
// scale, and the shadow, body and light colours of each original gem.
const gems = {
  FROST: { gem: [0, 2, .82], shadow: [.02, .1, .33], hue: [.05, .54, 1], glow: [.74, .97, 1] },
  RED: { gem: [-5, -10, .82], shadow: [.23, .02, .03], hue: [1, .21, .02], glow: [1, .76, .29] },
  GREEN: { gem: [0, -15, .8], shadow: [.02, .23, .09], hue: [.53, .73, .01], glow: [1, .98, .34] },
};

const vertex = `#version 300 es
out vec2 uv;
void main() {
    vec2 p = vec2(gl_VertexID == 1 ? 2.0 : 0.0, gl_VertexID == 2 ? 2.0 : 0.0);
    uv = vec2(p.x, 1.0 - p.y);
    gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
}`;

const fragment = `
in vec2 uv;
uniform sampler2D sky;
uniform vec3 state;
uniform vec3 gem;
uniform vec3 shadow;
uniform vec3 hue;
uniform vec3 glow;
out vec4 pixel;

void main() {
    vec2 aim = state.xy;
    if (gem.z == 0.0) {
        pixel = citadel(sky, uv, aim, state.z);
        return;
    }

    vec2 p = ((uv - 0.5) * 420.0 - gem.xy) / gem.z;
    vec2 focus = vec2(10.0, 28.0) * aim + vec2(0.0, 8.0);
    vec3 light = normalize(vec3(aim - vec2(0.52, 0.43), 0.63));
    vec4 glass = crystal(sky, p, focus, light, aim * vec2(1.0, 0.3), state.z, fwidth(p.x));
    float value = dot(glass.rgb, vec3(0.25, 0.57, 0.18));
    vec3 tint = mix(shadow, hue, smoothstep(0.22, 0.77, value));
    tint = mix(tint, glow, smoothstep(0.66, 0.96, value));
    tint = mix(tint, vec3(1.0), 0.75 * smoothstep(0.94, 1.0, value));
    vec2 q = turn(0.15 - 0.52 * aim.y - 0.22 * aim.x) * (p - focus);
    float flare = exp(-abs(q.y) * 0.26 - abs(q.x) * 0.013);
    vec3 ray = mix(glow, vec3(1.0), 0.65);
    pixel = vec4(mix(tint, ray, max(flare, 1.0 - glass.a)), max(glass.a * 0.80, flare));
}`;

function program(gl, shared) {
  const result = gl.createProgram();
  for (const [type, source] of [
    [gl.VERTEX_SHADER, vertex],
    [gl.FRAGMENT_SHADER, '#version 300 es\nprecision highp float;\n' + shared + fragment],
  ]) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw Error(gl.getShaderInfoLog(shader));
    gl.attachShader(result, shader);
    gl.deleteShader(shader);
  }
  gl.linkProgram(result);
  if (!gl.getProgramParameter(result, gl.LINK_STATUS)) throw Error(gl.getProgramInfoLog(result));
  return result;
}

async function start() {
  const canvas = document.createElement('canvas');
  const gl = canvas.getContext('webgl2', { antialias: false, depth: false, premultipliedAlpha: false });
  if (!gl) return;
  const image = new Image();
  image.src = 'images/citadel-sky.webp';
  const [source] = await Promise.all([fetch('prism.glsl').then(r => r.text()), image.decode()]);
  const shader = program(gl, source);
  gl.useProgram(shader);
  gl.bindTexture(gl.TEXTURE_2D, gl.createTexture());
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, image);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  const state = gl.getUniformLocation(shader, 'state');
  const gem = gl.getUniformLocation(shader, 'gem');

  // The two paintings are several screens apart. Reuse one context and
  // stop drawing entirely while the guide, gallery or media viewer is open.
  const hero = document.querySelector('.panorama .prism');
  const city = document.querySelector('.city-art .prism');
  const dialog = document.querySelector('dialog');
  let x = 0, y = 0, targetX = 0, targetY = 0, last = 0, time = 0, frame = 0;
  function render(now) {
    frame = 0;
    if (!canvas.isConnected || dialog.open) return;
    const dt = Math.min((now - last) / 1000, .1);
    last = now;
    time += dt;
    x += (targetX - x) * (1 - Math.exp(-10 * dt));
    y += (targetY - y) * (1 - Math.exp(-10 * dt));
    gl.uniform3f(state, x, y, time);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    frame = requestAnimationFrame(render);
  }
  function resume() {
    if (!frame) frame = requestAnimationFrame(render);
  }
  function selectGem() {
    for (const [key, value] of Object.entries(gems[hero.dataset.gem])) {
      gl.uniform3fv(gl.getUniformLocation(shader, key), value);
    }
  }
  const observer = new IntersectionObserver(entries => {
    for (const entry of entries) {
      const art = entry.target;
      if (entry.isIntersecting) {
        art.append(canvas);
        if (art === hero) selectGem();
        else gl.uniform3f(gem, 0, 0, 0);
        resume();
      } else if (art === canvas.parentElement) canvas.remove();
    }
  });
  observer.observe(hero);
  observer.observe(city);
  new MutationObserver(() => {
    if (canvas.parentElement !== hero) return;
    selectGem();
    canvas.animate({ opacity: [0, 1] }, 750);
  }).observe(hero, { attributes: true, attributeFilter: ['data-gem'] });
  new ResizeObserver(([{ contentRect: rect }]) => {
    if (!rect.width) return;
    const ratio = Math.min(devicePixelRatio, 1400 / rect.width);
    canvas.width = Math.round(rect.width * ratio);
    canvas.height = Math.round(rect.height * ratio);
    gl.viewport(0, 0, canvas.width, canvas.height);
  }).observe(canvas);
  dialog.addEventListener('close', resume);
  window.addEventListener('pointermove', event => {
    targetX = 2 * event.clientX / innerWidth - 1;
    targetY = 2 * event.clientY / innerHeight - 1;
  }, { passive: true });
  document.addEventListener('pointerleave', () => { targetX = targetY = 0; });
  canvas.addEventListener('webglcontextlost', () => {
    observer.disconnect();
    canvas.remove();
  });
}

// The original paintings and CSS glints remain available without WebGL.
if (CSS.supports('width', '1cqh')) {
  const motion = matchMedia('(prefers-reduced-motion: reduce)');
  const enable = () => start().catch(error => console.warn('棱镜使用静态插画', error));
  if (motion.matches) motion.addEventListener('change', enable, { once: true });
  else enable();
}
