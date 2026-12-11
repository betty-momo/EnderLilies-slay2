shader_type canvas_item;
render_mode blend_mix;

uniform int h_frames = 1;
uniform int v_frames = 1;
uniform bool anim_loop = false;
uniform float alpha_boost = 1.35;

void vertex() {
    int total_frames = max(h_frames * v_frames, 1);
    if (total_frames > 1) {
        vec2 grid = vec2(float(h_frames), float(v_frames));
        VERTEX /= grid;
        float frame_f = INSTANCE_CUSTOM.z * float(total_frames);
        int frame = anim_loop ? (int(frame_f) % total_frames) : clamp(int(frame_f), 0, total_frames - 1);
        vec2 cell_size = 1.0 / grid;
        vec2 cell_offset = vec2(float(frame % h_frames), float(frame / h_frames)) * cell_size;
        UV = UV * cell_size + cell_offset;
    }
}

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    float lum = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
    float a = clamp(pow(max(lum, 0.0), 0.85) * alpha_boost, 0.0, 1.0) * tex.a;
    COLOR = vec4(COLOR.rgb, COLOR.a * a);
}
