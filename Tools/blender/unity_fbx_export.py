"""Unity FBX Export — one-click Blender -> Unity export for this project.

Finds the Unity project by walking up from the saved .blend file, then writes
an FBX into Assets/Art/Models, mirroring the .blend's place under Art/Blender.

    Art/Blender/Buildings/house.blend  ->  Assets/Art/Models/Buildings/house.fbx

In Blender:   File > Export > Unity FBX,  or the "Unity" tab in the 3D View sidebar (N).
Headless:     blender -b file.blend --python Tools/blender/unity_fbx_export.py -- --export
"""

bl_info = {
    "name": "Unity FBX Export",
    "version": (1, 0, 0),
    "blender": (4, 2, 0),
    "location": "File > Export > Unity FBX, 3D View > Sidebar > Unity",
    "description": "Export the scene or selection as FBX into the Unity project's Assets/Art/Models",
    "category": "Import-Export",
}

import sys
from pathlib import Path

import bpy

SOURCE_DIR = ("Art", "Blender")              # .blend sources, outside Assets
TARGET_DIR = ("Assets", "Art", "Models")     # exported FBX, inside the Unity project


def find_unity_project(start: Path):
    """Nearest parent folder that looks like a Unity project, or None."""
    for folder in (start, *start.parents):
        if (folder / "Assets").is_dir() and (folder / "ProjectSettings").is_dir():
            return folder
    return None


def target_path(blend_file: Path):
    project = find_unity_project(blend_file.parent)
    if project is None:
        raise RuntimeError(
            "No Unity project found above this .blend file. "
            "Save it inside the project folder, e.g. in Art/Blender."
        )
    source_root = project.joinpath(*SOURCE_DIR)
    try:
        relative = blend_file.relative_to(source_root).with_suffix(".fbx")
    except ValueError:
        relative = Path(blend_file.stem + ".fbx")
    return project.joinpath(*TARGET_DIR) / relative


def export(selection_only=False):
    if not bpy.data.filepath:
        raise RuntimeError("Save the .blend file first.")
    out = target_path(Path(bpy.data.filepath))
    out.parent.mkdir(parents=True, exist_ok=True)

    if bpy.context.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    # Scale: FBX_SCALE_UNITS makes 1 Blender metre import as scale 1 in Unity.
    # Axes: left as Blender's; Unity fixes them on import with "Bake Axis
    # Conversion" (set by Assets/Editor/BlenderModelImport.cs). That works for
    # rigged and animated models too, unlike Blender's experimental
    # bake_space_transform.
    bpy.ops.export_scene.fbx(
        filepath=str(out),
        use_selection=selection_only,
        object_types={"MESH", "ARMATURE", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        use_custom_props=True,
        add_leaf_bones=False,
        use_armature_deform_only=True,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        path_mode="AUTO",
        embed_textures=False,
    )
    return out


class EXPORT_OT_unity_fbx(bpy.types.Operator):
    """Export as FBX into the Unity project's Assets/Art/Models"""

    bl_idname = "export_scene.unity_fbx"
    bl_label = "Export to Unity"
    bl_options = {"REGISTER"}

    selection_only: bpy.props.BoolProperty(
        name="Selection Only",
        description="Export only the selected objects",
        default=False,
    )

    def execute(self, context):
        try:
            out = export(self.selection_only)
        except RuntimeError as error:
            self.report({"ERROR"}, str(error))
            return {"CANCELLED"}
        self.report({"INFO"}, f"Exported {out}")
        return {"FINISHED"}


class VIEW3D_PT_unity_export(bpy.types.Panel):
    bl_label = "Unity Export"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "Unity"

    def draw(self, context):
        column = self.layout.column(align=True)
        column.operator(EXPORT_OT_unity_fbx.bl_idname, text="Export Scene").selection_only = False
        column.operator(EXPORT_OT_unity_fbx.bl_idname, text="Export Selection").selection_only = True


def menu_entry(self, context):
    self.layout.operator(EXPORT_OT_unity_fbx.bl_idname, text="Unity FBX")


CLASSES = (EXPORT_OT_unity_fbx, VIEW3D_PT_unity_export)


def register():
    for cls in CLASSES:
        bpy.utils.register_class(cls)
    bpy.types.TOPBAR_MT_file_export.append(menu_entry)


def unregister():
    bpy.types.TOPBAR_MT_file_export.remove(menu_entry)
    for cls in reversed(CLASSES):
        bpy.utils.unregister_class(cls)


if __name__ == "__main__":
    script_args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--export" in script_args:
        print(f"Exported {export()}")
    else:
        register()
