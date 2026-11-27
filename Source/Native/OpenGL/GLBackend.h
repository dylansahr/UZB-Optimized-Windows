
#pragma once

#include "../Backend.h"

class GLBackend : public Backend
{
public:
	RenderDevice* NewRenderDevice(void* disp, void* window, bool debug) override;
	void DeleteRenderDevice(RenderDevice* device) override;

	VertexBuffer* NewVertexBuffer() override;
	void DeleteVertexBuffer(VertexBuffer* buffer) override;

	IndexBuffer* NewIndexBuffer() override;
	void DeleteIndexBuffer(IndexBuffer* buffer) override;

	Texture* NewTexture() override;
	void DeleteTexture(Texture* texture) override;
};
