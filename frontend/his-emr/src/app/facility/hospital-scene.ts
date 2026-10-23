import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { FacilityFloor, FacilityLayout, FacilitySpace, MINOR_SPACE_TYPES, markerColor } from './facility.models';

/**
 * Wall lines on the plan are wall faces; each becomes a thin panel this thick (metres). Walls are
 * cut away at sill height, as an architectural cutaway is, so the drawing on the floor stays legible.
 */
const WALL_HEIGHT = 1.4;
const WALL_THICKNESS = 0.07;

export interface HospitalSceneEvents {
  pick(spaceCode: string | null): void;
  hover(spaceCode: string | null, clientX: number, clientY: number): void;
}

interface FloorView {
  floor: FacilityFloor;
  group: THREE.Group;
  walls: THREE.InstancedMesh | null;
  markers: THREE.InstancedMesh;
  spaces: FacilitySpace[];
}

/**
 * The hospital in 3D: each floor is a slab carrying its own plan drawing, the traced wall lines
 * stand up as walls, and every labelled space is a marker -- coloured by use, or by bed occupancy
 * for ward rooms. Floors stack at their real elevations, optionally pulled apart ("explode") so
 * the lower ones stay visible, or one floor is isolated. Renders on demand only: nothing runs
 * while nobody is moving the camera.
 *
 * Coordinates: the plan's x (east) is the scene's x, the plan's y (south) is the scene's z, height
 * is y; everything is centred on the building.
 */
export class HospitalScene {
  private readonly renderer: THREE.WebGLRenderer;
  private readonly scene = new THREE.Scene();
  private readonly camera: THREE.PerspectiveCamera;
  private readonly controls: OrbitControls;
  private readonly raycaster = new THREE.Raycaster();
  private readonly pointer = new THREE.Vector2();
  private readonly resizeObserver: ResizeObserver;
  private readonly unitBox = new THREE.BoxGeometry(1, 1, 1);
  private readonly unitMarker = new THREE.CylinderGeometry(1, 1, 1, 20);
  private readonly wallMaterial = new THREE.MeshStandardMaterial({ color: 0xdfe3e8, roughness: 0.85 });
  private readonly markerMaterial = new THREE.MeshStandardMaterial({ roughness: 0.4 });
  private readonly selection: THREE.Group;
  private readonly floors: FloorView[] = [];
  private readonly textures: THREE.Texture[] = [];
  private readonly matrix = new THREE.Matrix4();
  private centerX = 0;
  private centerZ = 0;
  private minElevation = 0;
  private explode = 1.6;
  private isolated: string | null = null;
  private wallsVisible = true;
  private selectedCode: string | null = null;
  private renderQueued = false;
  private hoverQueued = false;
  private downAt: { x: number; y: number } | null = null;
  private disposed = false;

  constructor(
    private readonly container: HTMLElement,
    private readonly events: HospitalSceneEvents,
  ) {
    this.renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    this.renderer.setClearColor(0x000000, 0);
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.domElement.classList.add('hospital-scene__canvas');
    container.appendChild(this.renderer.domElement);

    this.camera = new THREE.PerspectiveCamera(45, 1, 0.5, 600);
    this.controls = new OrbitControls(this.camera, this.renderer.domElement);
    this.controls.maxPolarAngle = Math.PI * 0.49;
    this.controls.minDistance = 4;
    this.controls.maxDistance = 160;
    this.controls.addEventListener('change', () => this.requestRender());

    this.scene.add(new THREE.HemisphereLight(0xffffff, 0x8899aa, 1.6));
    const sun = new THREE.DirectionalLight(0xffffff, 1.6);
    sun.position.set(25, 60, 15);
    this.scene.add(sun);

    const ring = new THREE.Mesh(
      new THREE.TorusGeometry(1.1, 0.12, 12, 48),
      new THREE.MeshBasicMaterial({ color: 0x1e88e5 }),
    );
    ring.rotation.x = Math.PI / 2;
    const beam = new THREE.Mesh(
      new THREE.CylinderGeometry(0.06, 0.06, 6, 8),
      new THREE.MeshBasicMaterial({ color: 0x1e88e5, transparent: true, opacity: 0.55 }),
    );
    beam.position.y = 3;
    this.selection = new THREE.Group();
    this.selection.add(ring, beam);
    this.selection.visible = false;
    this.scene.add(this.selection);

    const canvas = this.renderer.domElement;
    canvas.addEventListener('pointerdown', this.onPointerDown);
    canvas.addEventListener('pointerup', this.onPointerUp);
    canvas.addEventListener('pointermove', this.onPointerMove);
    canvas.addEventListener('pointerleave', this.onPointerLeave);

    this.resizeObserver = new ResizeObserver(() => this.resize());
    this.resizeObserver.observe(container);
    this.resize();
  }

  /** Builds every floor. Plan images are optional: a floor without one is a plain slab. */
  load(layout: FacilityLayout, plans: ReadonlyMap<string, THREE.Texture>): void {
    const reference = layout.floors.find((f) => f.hasPlan) ?? layout.floors[0];
    if (!reference) return;
    this.centerX = reference.planOriginX + reference.planWidthM / 2;
    this.centerZ = reference.planOriginY + reference.planHeightM / 2;
    this.minElevation = Math.min(...layout.floors.map((f) => f.elevationM));

    for (const floor of layout.floors) {
      const group = new THREE.Group();
      group.name = floor.code;

      const texture = plans.get(floor.id) ?? null;
      if (texture) {
        texture.colorSpace = THREE.SRGBColorSpace;
        texture.anisotropy = this.renderer.capabilities.getMaxAnisotropy();
        this.textures.push(texture);
      }
      const slab = new THREE.Mesh(
        new THREE.PlaneGeometry(floor.planWidthM, floor.planHeightM),
        new THREE.MeshBasicMaterial({ map: texture, color: texture ? 0xffffff : 0xeceff1, side: THREE.DoubleSide }),
      );
      slab.rotation.x = -Math.PI / 2;
      slab.position.set(
        floor.planOriginX + floor.planWidthM / 2 - this.centerX,
        0,
        floor.planOriginY + floor.planHeightM / 2 - this.centerZ,
      );
      group.add(slab);

      const walls = this.buildWalls(floor);
      if (walls) group.add(walls);

      const spaces = layout.spaces.filter((s) => s.floorCode === floor.code);
      const markers = this.buildMarkers(spaces);
      group.add(markers);

      this.scene.add(group);
      this.floors.push({ floor, group, walls, markers, spaces });
    }

    this.layoutFloors();
    this.resetView();
  }

  /** New bed statuses without rebuilding the building (the layout's spaces in the same order). */
  refreshSpaces(layout: FacilityLayout): void {
    for (const view of this.floors) {
      view.spaces = layout.spaces.filter((s) => s.floorCode === view.floor.code);
      view.spaces.forEach((space, index) => view.markers.setColorAt(index, new THREE.Color(markerColor(space))));
      if (view.markers.instanceColor) view.markers.instanceColor.needsUpdate = true;
    }
    this.requestRender();
  }

  setExplode(factor: number): void {
    this.explode = factor;
    this.layoutFloors();
  }

  isolate(floorCode: string | null): void {
    this.isolated = floorCode;
    this.layoutFloors();
    this.resetView();
  }

  setWallsVisible(visible: boolean): void {
    this.wallsVisible = visible;
    for (const view of this.floors) if (view.walls) view.walls.visible = visible;
    this.requestRender();
  }

  select(spaceCode: string | null): void {
    this.selectedCode = spaceCode;
    this.placeSelection();
    this.requestRender();
  }

  /** Brings a space into view, closer in, keeping the current viewing direction. */
  focus(spaceCode: string): void {
    const position = this.markerPosition(spaceCode);
    if (!position) return;
    const offset = this.camera.position.clone().sub(this.controls.target).setLength(26);
    this.controls.target.copy(position);
    this.camera.position.copy(position).add(offset);
    this.controls.update();
    this.requestRender();
  }

  resetView(): void {
    const target = new THREE.Vector3(0, this.isolated ? this.floorY(this.isolated) : this.stackMiddle(), 0);
    this.controls.target.copy(target);
    // Far enough back to frame the whole stack (or the one floor) whatever the spacing.
    const span = this.isolated ? 0 : this.stackHeight();
    const distance = this.isolated ? 38 : Math.max(52, span * 1.25 + 38);
    this.camera.position.copy(target).add(new THREE.Vector3(0.55, 0.62, 0.75).normalize().multiplyScalar(distance));
    this.controls.update();
    this.requestRender();
  }

  dispose(): void {
    this.disposed = true;
    this.resizeObserver.disconnect();
    const canvas = this.renderer.domElement;
    canvas.removeEventListener('pointerdown', this.onPointerDown);
    canvas.removeEventListener('pointerup', this.onPointerUp);
    canvas.removeEventListener('pointermove', this.onPointerMove);
    canvas.removeEventListener('pointerleave', this.onPointerLeave);
    this.controls.dispose();
    this.scene.traverse((object) => {
      if (object instanceof THREE.Mesh) {
        if (object.geometry !== this.unitBox && object.geometry !== this.unitMarker) object.geometry.dispose();
        const materials = Array.isArray(object.material) ? object.material : [object.material];
        for (const material of materials) if (material !== this.wallMaterial && material !== this.markerMaterial) material.dispose();
      }
    });
    this.unitBox.dispose();
    this.unitMarker.dispose();
    this.wallMaterial.dispose();
    this.markerMaterial.dispose();
    for (const texture of this.textures) texture.dispose();
    this.renderer.dispose();
    canvas.remove();
  }

  private buildWalls(floor: FacilityFloor): THREE.InstancedMesh | null {
    if (floor.walls.length === 0) return null;
    const mesh = new THREE.InstancedMesh(this.unitBox, this.wallMaterial, floor.walls.length);
    const position = new THREE.Vector3();
    const rotation = new THREE.Quaternion();
    const scale = new THREE.Vector3();
    const up = new THREE.Vector3(0, 1, 0);
    floor.walls.forEach(([x1, y1, x2, y2], index) => {
      const dx = x2 - x1;
      const dz = y2 - y1;
      position.set((x1 + x2) / 2 - this.centerX, WALL_HEIGHT / 2, (y1 + y2) / 2 - this.centerZ);
      rotation.setFromAxisAngle(up, -Math.atan2(dz, dx));
      scale.set(Math.hypot(dx, dz) + WALL_THICKNESS, WALL_HEIGHT, WALL_THICKNESS);
      mesh.setMatrixAt(index, this.matrix.compose(position, rotation, scale));
    });
    mesh.instanceMatrix.needsUpdate = true;
    mesh.visible = this.wallsVisible;
    mesh.raycast = () => undefined; // walls never intercept a pick
    return mesh;
  }

  private buildMarkers(spaces: FacilitySpace[]): THREE.InstancedMesh {
    const mesh = new THREE.InstancedMesh(this.unitMarker, this.markerMaterial, Math.max(spaces.length, 1));
    mesh.count = spaces.length;
    const position = new THREE.Vector3();
    const rotation = new THREE.Quaternion();
    const scale = new THREE.Vector3();
    spaces.forEach((space, index) => {
      const [radius, height] = space.beds.length ? [0.55, 1.1] : MINOR_SPACE_TYPES.has(space.type) ? [0.22, 0.12] : [0.4, 0.3];
      position.set(space.anchorX - this.centerX, height / 2 + 0.02, space.anchorY - this.centerZ);
      scale.set(radius, height, radius);
      mesh.setMatrixAt(index, this.matrix.compose(position, rotation, scale));
      mesh.setColorAt(index, new THREE.Color(markerColor(space)));
    });
    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
    return mesh;
  }

  private layoutFloors(): void {
    for (const view of this.floors) {
      view.group.visible = this.isolated === null || view.floor.code === this.isolated;
      view.group.position.y = this.floorY(view.floor.code);
    }
    this.placeSelection();
    this.requestRender();
  }

  private floorY(code: string): number {
    const floor = this.floors.find((v) => v.floor.code === code)?.floor;
    return floor ? (floor.elevationM - this.minElevation) * this.explode : 0;
  }

  private stackHeight(): number {
    if (this.floors.length === 0) return 0;
    const ys = this.floors.map((v) => this.floorY(v.floor.code));
    return Math.max(...ys) - Math.min(...ys);
  }

  private stackMiddle(): number {
    if (this.floors.length === 0) return 0;
    const ys = this.floors.map((v) => this.floorY(v.floor.code));
    return (Math.min(...ys) + Math.max(...ys)) / 2;
  }

  private markerPosition(spaceCode: string): THREE.Vector3 | null {
    for (const view of this.floors) {
      const space = view.spaces.find((s) => s.code === spaceCode);
      if (space) return new THREE.Vector3(space.anchorX - this.centerX, this.floorY(view.floor.code), space.anchorY - this.centerZ);
    }
    return null;
  }

  private placeSelection(): void {
    const position = this.selectedCode ? this.markerPosition(this.selectedCode) : null;
    const floorCode = this.selectedCode ? this.floors.find((v) => v.spaces.some((s) => s.code === this.selectedCode))?.floor.code : null;
    this.selection.visible = !!position && (this.isolated === null || this.isolated === floorCode);
    if (position) this.selection.position.copy(position).setY(position.y + 0.05);
  }

  private pick(clientX: number, clientY: number): string | null {
    const rect = this.renderer.domElement.getBoundingClientRect();
    this.pointer.set(((clientX - rect.left) / rect.width) * 2 - 1, -((clientY - rect.top) / rect.height) * 2 + 1);
    this.raycaster.setFromCamera(this.pointer, this.camera);
    const targets = this.floors.filter((v) => v.group.visible).map((v) => v.markers);
    const hit = this.raycaster.intersectObjects(targets, false)[0];
    if (!hit || hit.instanceId === undefined) return null;
    const view = this.floors.find((v) => v.markers === hit.object);
    return view?.spaces[hit.instanceId]?.code ?? null;
  }

  private readonly onPointerDown = (event: PointerEvent): void => {
    this.downAt = { x: event.clientX, y: event.clientY };
  };

  private readonly onPointerUp = (event: PointerEvent): void => {
    // A drag that rotates the camera is not a click on whatever it ends over.
    if (!this.downAt || Math.hypot(event.clientX - this.downAt.x, event.clientY - this.downAt.y) > 6) return;
    this.downAt = null;
    this.events.pick(this.pick(event.clientX, event.clientY));
  };

  private readonly onPointerMove = (event: PointerEvent): void => {
    if (event.buttons !== 0 || this.hoverQueued) return;
    this.hoverQueued = true;
    requestAnimationFrame(() => {
      this.hoverQueued = false;
      if (this.disposed) return;
      const code = this.pick(event.clientX, event.clientY);
      this.renderer.domElement.style.cursor = code ? 'pointer' : '';
      this.events.hover(code, event.clientX, event.clientY);
    });
  };

  private readonly onPointerLeave = (): void => {
    this.events.hover(null, 0, 0);
  };

  private resize(): void {
    const width = this.container.clientWidth;
    const height = this.container.clientHeight;
    if (width === 0 || height === 0) return;
    this.renderer.setSize(width, height, false);
    this.camera.aspect = width / height;
    this.camera.updateProjectionMatrix();
    this.requestRender();
  }

  private requestRender(): void {
    if (this.renderQueued || this.disposed) return;
    this.renderQueued = true;
    requestAnimationFrame(() => {
      this.renderQueued = false;
      if (!this.disposed) this.renderer.render(this.scene, this.camera);
    });
  }
}
