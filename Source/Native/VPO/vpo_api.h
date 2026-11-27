//------------------------------------------------------------------------
//  Visplane Overflow Library
//------------------------------------------------------------------------
//
//  Copyright (C) 1993-1996 Id Software, Inc.
//  Copyright (C) 2005      Simon Howard
//  Copyright (C) 2012-2014 Andrew Apted
//
//  This program is free software; you can redistribute it and/or
//  modify it under the terms of the GNU General Public License
//  as published by the Free Software Foundation; either version 2
//  of the License, or (at your option) any later version.
//
//  This program is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//  GNU General Public License for more details.
//
//------------------------------------------------------------------------

#ifndef __VPO_API_H__
#define __VPO_API_H__

typedef void* VPOContext;

#ifdef __cplusplus
extern "C" {
#endif

VPOContext VPO_NewContext();
void VPO_DeleteContext(VPOContext ctx);

const char *VPO_GetError(VPOContext ctx);

int VPO_LoadWAD(VPOContext ctx, const char *wad_filename);

void VPO_FreeWAD(VPOContext ctx);

const char * VPO_GetMapName(VPOContext ctx, unsigned int index, bool *is_hexen = NULL);

int VPO_OpenMap(VPOContext ctx, const char *map_name, bool *is_hexen = NULL);

void VPO_CloseMap(VPOContext ctx);

int VPO_GetLinedef(VPOContext ctx, unsigned int index, int *x1, int *y1, int *x2, int *y2);

int VPO_GetSeg(VPOContext ctx, unsigned int index, int *linedef, int *side, int *x1, int *y1, int *x2, int *y2);

void VPO_GetBBox(VPOContext ctx, int *x1, int *y1, int *x2, int *y2);

void VPO_OpenDoorSectors(VPOContext ctx, int dir);


#define RESULT_OK         0
#define RESULT_BAD_Z     -1
#define RESULT_IN_VOID   -2
#define RESULT_OVERFLOW  -3

int VPO_TestSpot(VPOContext ctx,
                 int x, int y, int dz, int angle,
                 int *num_visplanes,
                 int *num_drawsegs,
                 int *num_openings,
                 int *num_solidsegs);

#ifdef __cplusplus
}
#endif

#endif

