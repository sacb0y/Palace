/* Loads one FBX with the same axis/unit options as palace_mesh3d and prints facts.
 * Built by the unit test with the system C compiler; not a product helper. */
#include "../../../Native/mesh3d/third_party/ufbx/ufbx.h"

#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(int argc, char** argv)
{
    if (argc < 2) {
        fprintf(stderr, "usage: fbx_probe <file>\n");
        return 2;
    }

    ufbx_load_opts opts;
    memset(&opts, 0, sizeof(opts));
    opts.target_axes = ufbx_axes_right_handed_y_up;
    opts.target_unit_meters = 1.0;
    opts.space_conversion = UFBX_SPACE_CONVERSION_MODIFY_GEOMETRY;
    opts.generate_missing_normals = true;

    ufbx_error error;
    ufbx_scene* scene = ufbx_load_file(argv[1], &opts, &error);
    if (!scene) {
        fprintf(stderr, "load failed: %s\n", error.description.data ? error.description.data : "?");
        return 1;
    }

    double minx = 1e30, miny = 1e30, minz = 1e30;
    double maxx = -1e30, maxy = -1e30, maxz = -1e30;
    size_t meshes = 0;
    size_t verts = 0;
    for (size_t ni = 0; ni < scene->nodes.count; ++ni) {
        ufbx_node* node = scene->nodes.data[ni];
        if (!node || !node->mesh) {
            continue;
        }
        meshes++;
        ufbx_mesh* mesh = node->mesh;
        for (size_t vi = 0; vi < mesh->num_vertices; ++vi) {
            ufbx_vec3 p = mesh->vertices.data[vi];
            p = ufbx_transform_position(&node->geometry_to_world, p);
            if (p.x < minx) minx = p.x;
            if (p.y < miny) miny = p.y;
            if (p.z < minz) minz = p.z;
            if (p.x > maxx) maxx = p.x;
            if (p.y > maxy) maxy = p.y;
            if (p.z > maxz) maxz = p.z;
            verts++;
        }
    }

    printf("meshes=%zu\n", meshes);
    printf("verts=%zu\n", verts);
    printf("up=%d\n", (int)scene->settings.axes.up);
    printf("unit_meters=%.6f\n", scene->settings.unit_meters);
    printf("bounds=%.5f,%.5f,%.5f,%.5f,%.5f,%.5f\n", minx, miny, minz, maxx, maxy, maxz);
    printf("height_y=%.5f\n", maxy - miny);
    printf("binary=%d\n", scene->metadata.ascii ? 0 : 1);
    ufbx_free_scene(scene);
    return 0;
}
