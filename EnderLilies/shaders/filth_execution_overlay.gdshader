shader_type canvas_item;
render_mode blend_mix;

uniform sampler2D vein_texture : filter_linear, repeat_enable;
uniform sampler2D crack_texture : filter_linear, repeat_enable;
uniform sampler2D crack_emi_texture : filter_linear, repeat_enable;
uniform sampler2D dissolve_texture : filter_linear, repeat_enable;

uniform vec2 pattern_origin = vec2(0.0, 0.0);
uniform vec2 pattern_size = vec2(240.0, 300.0);

// 0..1: In-combat progressive Filth corruption (Filth / CurrentHp).
uniform float corruption : hint_range(0.0, 1.0) = 0.0;
// 0..1: Stone petrification drain at 0 HP / execution.
uniform float petrify : hint_range(0.0, 1.0) = 0.0;
// 0..2: Inner fissure glow (0..0.45 crimson pulse in combat; >0.5 pure white holy light).
uniform float fissure_light : hint_range(0.0, 2.0) = 0.0;
// 0..1: Holy white wash right as purification triggers.
uniform float purification : hint_range(0.0, 1.0) = 0.0;
// 0..1: Top-to-bottom sand/ash erosion dissolve.
uniform float dissolve : hint_range(0.0, 1.0) = 0.0;

varying vec2 canvas_position;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

void vertex() {
    canvas_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
    vec4 base = COLOR;
    if (base.a <= 0.001 || dissolve >= 0.999) {
        COLOR = vec4(base.rgb, 0.0);
    } else {
        vec2 safe_size = max(pattern_size, vec2(32.0));
        vec2 local_uv = (canvas_position - pattern_origin) / safe_size;
        float y_norm = clamp(local_uv.y, 0.0, 1.0);
        float x_norm = clamp(local_uv.x, 0.0, 1.0);

        vec3 rgb = base.rgb;
        float lum = dot(rgb, vec3(0.299, 0.587, 0.114));

        // Phase 1: Progressive in-combat Filth corruption (ashen pallor + organic crimson veins).
        if (corruption > 0.001) {
            float desat = clamp(corruption * 0.62, 0.0, 0.68);
            vec3 pallid = mix(rgb, vec3(lum * 0.82, lum * 0.78, lum * 0.84), desat);
            pallid *= mix(1.0, 0.66, corruption);

            vec4 veins_a = texture(vein_texture, local_uv * vec2(1.15, 1.15) + vec2(0.07, 0.04));
            vec4 veins_b = texture(vein_texture, local_uv * vec2(1.75, 1.75) + vec2(0.41, 0.29));
            float vein_mask = clamp(max(veins_a.a, veins_b.a * 0.75) * 1.35, 0.0, 1.0);
            float vein_strength = smoothstep(0.12, 0.95, corruption) * vein_mask;
            vec3 blight_vein_col = vec3(0.36, 0.018, 0.045);
            rgb = mix(pallid, blight_vein_col, vein_strength * 0.82);
        }

        // Phase 2: Petrification into weathered grey-white stone + deep cracks.
        float crack_stage = max(petrify, smoothstep(0.65, 1.0, corruption) * 0.45);
        float emi_mask = 0.0;
        if (crack_stage > 0.001 || fissure_light > 0.001) {
            vec2 crack_uv1 = local_uv * vec2(1.1, 1.1) + vec2(0.05, 0.08);
            vec2 crack_uv2 = local_uv * vec2(1.65, 1.55) + vec2(0.37, 0.52);
            vec4 c1 = texture(crack_texture, crack_uv1);
            vec4 c2 = texture(crack_texture, crack_uv2);
            float crack_alpha = clamp(max(c1.a, c2.a * 0.75), 0.0, 1.0);

            float e1 = texture(crack_emi_texture, crack_uv1).r;
            float e2 = texture(crack_emi_texture, crack_uv2).r;
            emi_mask = clamp(max(e1, e2 * 0.8) * 4.2, 0.0, 1.0);

            if (petrify > 0.001) {
                float fine_stone = hash21(floor(canvas_position * 0.75)) * 0.07 + hash21(floor(canvas_position * 0.25)) * 0.05;
                float stone_lum = clamp(lum * 0.68 + 0.24 + fine_stone - 0.06, 0.16, 0.88);
                vec3 stone_col = vec3(stone_lum * 0.94, stone_lum * 0.95, stone_lum * 1.0);
                rgb = mix(rgb, stone_col, petrify);
                // Carve dark stone crevices before light bursts through.
                float dark_seam = crack_alpha * petrify * (1.0 - clamp(fissure_light * 0.65, 0.0, 1.0));
                rgb = mix(rgb, vec3(0.12, 0.11, 0.13), dark_seam * 0.85);
            }

            if (fissure_light > 0.001) {
                float white_ratio = smoothstep(0.35, 0.95, fissure_light);
                vec3 crimson_glow = vec3(0.85, 0.06, 0.12);
                vec3 holy_glow = vec3(1.55, 1.58, 1.68);
                vec3 seam_glow = mix(crimson_glow, holy_glow, white_ratio);
                float glow_weight = max(emi_mask, crack_alpha * 0.55) * clamp(fissure_light, 0.0, 1.6);
                rgb = mix(rgb, seam_glow, clamp(glow_weight * 0.88, 0.0, 1.0));
            }
        }

        // Phase 3: Holy white radiance wash.
        if (purification > 0.001) {
            rgb = mix(rgb, vec3(1.38, 1.40, 1.46), purification * 0.65);
        }

        // Phase 4: Top-to-bottom sand & ash crumbling dissolve with glowing ash rim.
        float out_alpha = base.a;
        if (dissolve > 0.001) {
            vec2 mirrored_uv = abs(fract(local_uv * vec2(1.6, 1.6)) * 2.0 - 1.0);
            float tex_grain = texture(dissolve_texture, mirrored_uv * vec2(0.55, 0.85) + vec2(0.15, 0.05)).r;
            float fine_grain = hash21(floor(canvas_position * 0.95));
            float edge_dist = abs(x_norm - 0.5) * 0.20;
            // Lower values dissolve first: top (y_norm=0) and outer edges crumble first, sweeping down to feet.
            float field = clamp(y_norm * 0.58 - edge_dist + tex_grain * 0.24 + fine_grain * 0.22, 0.0, 1.0);
            float cutoff = mix(-0.08, 1.08, dissolve);
            float margin = field - cutoff;

            if (margin < 0.0) {
                out_alpha = 0.0;
            } else if (margin < 0.10) {
                float rim = 1.0 - (margin / 0.10);
                vec3 ash_rim = mix(vec3(0.78, 0.79, 0.82), vec3(1.60, 1.62, 1.70), rim * rim);
                rgb = mix(rgb, ash_rim, rim * 0.92);
                out_alpha *= smoothstep(0.0, 0.028, margin);
            }
        }

        COLOR = vec4(rgb, out_alpha);
    }
}
